using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using StudyPortal.Application.Taxonomy;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Taxonomy;

/// <summary>
/// Singleton that keeps one <see cref="TaxonomySnapshot"/> in memory.
/// Rebuilt lazily after <see cref="Invalidate"/>; concurrent requests during a rebuild wait for the same build.
/// </summary>
internal sealed partial class TaxonomyProvider(IServiceScopeFactory scopeFactory, ILogger<TaxonomyProvider> logger)
    : ITaxonomyProvider, IDisposable
{
    private readonly SemaphoreSlim _buildLock = new(1, 1);
    private volatile TaxonomySnapshot? _snapshot;
    private int _version;

    public async ValueTask<TaxonomySnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        if (_snapshot is { } cached)
        {
            return cached;
        }

        await _buildLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_snapshot is { } builtWhileWaiting)
            {
                return builtWhileWaiting;
            }

            var versionAtStart = Volatile.Read(ref _version);
            var snapshot = await BuildAsync(cancellationToken).ConfigureAwait(false);

            // If Invalidate() ran during the build, serve this snapshot but don't cache it.
            if (versionAtStart == Volatile.Read(ref _version))
            {
                _snapshot = snapshot;
            }

            return snapshot;
        }
        finally
        {
            _buildLock.Release();
        }
    }

    public void Invalidate()
    {
        Interlocked.Increment(ref _version);
        _snapshot = null;
        LogInvalidated(logger);
    }

    public void Dispose() => _buildLock.Dispose();

    private async Task<TaxonomySnapshot> BuildAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var categories = await db.Categories
            .AsNoTracking()
            .Select(c => new CategoryNode(
                c.Id, c.ParentId, c.Kind, c.Name, c.Slug.Value, c.Path, c.Depth, c.SortOrder,
                c.IsPublished, c.SeoTitle, c.SeoDescription, c.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var types = await db.ResourceTypes
            .AsNoTracking()
            .Select(t => new ResourceTypeNode(t.Id, t.Name, t.Slug.Value, t.SortOrder))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        LogBuilt(logger, categories.Count, types.Count);
        return new TaxonomySnapshot(categories, types);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Taxonomy snapshot built: {Categories} categories, {Types} resource types")]
    private static partial void LogBuilt(ILogger logger, int categories, int types);

    [LoggerMessage(Level = LogLevel.Information, Message = "Taxonomy snapshot invalidated")]
    private static partial void LogInvalidated(ILogger logger);
}
