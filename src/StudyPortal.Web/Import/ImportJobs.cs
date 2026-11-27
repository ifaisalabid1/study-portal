using System.Collections.Concurrent;
using System.Threading.Channels;

using Microsoft.AspNetCore.OutputCaching;

using StudyPortal.Application.Import;
using StudyPortal.Web.Http;

namespace StudyPortal.Web.Import;

public enum ImportJobState
{
    Queued,
    Running,
    Finished,

    /// <summary>Stopped by an unexpected error or a shutdown. Rows saved before that stay saved.</summary>
    Crashed,
}

/// <summary>A consistent copy of a job's state, for rendering.</summary>
public sealed record ImportJobSnapshot(
    ImportJobState State, int Saved, int ToSave, IReadOnlyList<ImportRowResult> Rows, ImportReport? Result, string? Error);

/// <summary>One import of a staged batch. Written by <see cref="ImportWorker"/>, read by the page.</summary>
public sealed class ImportJob(string batch, ImportKind kind, ExistingRowMode mode, DateTime queuedAt) : IProgress<ImportProgress>
{
    private readonly Lock _gate = new();
    private readonly List<ImportRowResult> _rows = [];
    private ImportJobState _state = ImportJobState.Queued;
    private int _saved;
    private int _toSave;
    private ImportReport? _result;
    private string? _error;

    public string Batch { get; } = batch;
    public ImportKind Kind { get; } = kind;
    public ExistingRowMode Mode { get; } = mode;
    public DateTime QueuedAt { get; } = queuedAt;

    public bool IsDone
    {
        get
        {
            lock (_gate)
            {
                return _state is ImportJobState.Finished or ImportJobState.Crashed;
            }
        }
    }

    public ImportJobSnapshot Snapshot()
    {
        lock (_gate)
        {
            return new ImportJobSnapshot(_state, _saved, _toSave, [.. _rows], _result, _error);
        }
    }

    public void Report(ImportProgress value)
    {
        ArgumentNullException.ThrowIfNull(value);
        lock (_gate)
        {
            _saved = value.Saved;
            _toSave = value.ToSave;
            if (value.Row is { } row)
            {
                _rows.Add(row);
            }
        }
    }

    internal void Start() => Set(ImportJobState.Running);

    internal void Finish(ImportReport result)
    {
        lock (_gate)
        {
            _result = result;
            _state = ImportJobState.Finished;
        }
    }

    internal void Crash(string error)
    {
        lock (_gate)
        {
            _error = error;
            _state = ImportJobState.Crashed;
        }
    }

    private void Set(ImportJobState state)
    {
        lock (_gate)
        {
            _state = state;
        }
    }
}

/// <summary>
/// Imports run one at a time in the background: a big batch (PDF rendering, R2 uploads) can outlast Cloudflare's
/// 100-second response timeout, and SQLite has one writer anyway. Jobs live in memory; a restart forgets them,
/// but every saved row is already in the database and a rerun with "update" finishes the rest.
/// </summary>
public sealed class ImportScheduler(TimeProvider clock)
{
    private static readonly TimeSpan KeepFinished = TimeSpan.FromDays(1);

    private readonly Lock _gate = new();
    private readonly Channel<ImportJob> _channel = Channel.CreateUnbounded<ImportJob>(new UnboundedChannelOptions { SingleReader = true });
    private readonly ConcurrentDictionary<string, ImportJob> _jobs = new(StringComparer.Ordinal);

    internal ChannelReader<ImportJob> Reader => _channel.Reader;

    public ImportJob? Find(string? batch) => batch is not null && _jobs.TryGetValue(batch, out var job) ? job : null;

    /// <summary>Queues the batch, unless it is already queued or running (a double-click): then that job is returned.</summary>
    public ImportJob Enqueue(string batch, ImportKind kind, ExistingRowMode mode)
    {
        lock (_gate)
        {
            if (_jobs.TryGetValue(batch, out var current) && !current.IsDone)
            {
                return current;
            }

            var now = clock.GetUtcNow().UtcDateTime;
            foreach (var old in _jobs.Values.Where(j => j.IsDone && now - j.QueuedAt > KeepFinished))
            {
                _jobs.TryRemove(old.Batch, out _);
            }

            var job = new ImportJob(batch, kind, mode, now);
            _jobs[batch] = job;
            _channel.Writer.TryWrite(job);
            return job;
        }
    }
}

/// <summary>Runs queued imports. When one finishes, the staged files are deleted and the public page cache is cleared.</summary>
public sealed partial class ImportWorker(
    ImportScheduler scheduler,
    ImportStaging staging,
    IServiceScopeFactory scopes,
    IOutputCacheStore cache,
    ILogger<ImportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in scheduler.Reader.ReadAllAsync(stoppingToken))
        {
            await RunAsync(job, stoppingToken);
        }
    }

    private async Task RunAsync(ImportJob job, CancellationToken stoppingToken)
    {
        job.Start();
        try
        {
            ImportReport report;
            var scope = scopes.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                var options = new ImportOptions(DryRun: false, job.Mode);
                var csv = staging.OpenCsv(job.Batch);
                await using (csv.ConfigureAwait(false))
                {
                    if (job.Kind == ImportKind.Resources)
                    {
                        using var files = staging.OpenFiles(job.Batch);
                        report = await scope.ServiceProvider.GetRequiredService<IResourceImporter>()
                            .ImportAsync(csv, files, options, job, stoppingToken);
                    }
                    else
                    {
                        report = await scope.ServiceProvider.GetRequiredService<IQuestionImporter>()
                            .ImportAsync(csv, options, job, stoppingToken);
                    }
                }
            }

            job.Finish(report);
            if (report.Applied)
            {
                staging.Delete(job.Batch); // keep an invalid batch: the admin can still read its report
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                var created = report.Count(ImportOutcome.Created);
                var updated = report.Count(ImportOutcome.Updated);
                var failed = report.Count(ImportOutcome.Failed);
                LogFinished(job.Batch, created, updated, failed);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            job.Crash("The server stopped during the import. Rows saved so far are kept; import the same files again with “Update existing” to finish.");
        }
#pragma warning disable CA1031 // a failed job must not stop the worker
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogCrashed(ex, job.Batch);
            job.Crash("The import stopped on an unexpected error (see the server log). Rows saved so far are kept.");
        }
        finally
        {
            // Rows may have been saved even when the job crashed.
            await cache.EvictByTagAsync(PublicPageCache.Tag, CancellationToken.None);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Import {Batch} finished: {Created} created, {Updated} updated, {Failed} failed")]
    private partial void LogFinished(string batch, int created, int updated, int failed);

    [LoggerMessage(Level = LogLevel.Error, Message = "Import {Batch} crashed")]
    private partial void LogCrashed(Exception exception, string batch);
}

public static class ImportServiceCollectionExtensions
{
    public static IServiceCollection AddResourceImport(this IServiceCollection services)
    {
        services.AddSingleton<ImportStaging>();
        services.AddSingleton<ImportScheduler>();
        services.AddHostedService<ImportWorker>();
        return services;
    }
}