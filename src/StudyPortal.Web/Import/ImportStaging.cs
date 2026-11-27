using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

using StudyPortal.Application.Import;

namespace StudyPortal.Web.Import;

/// <summary>
/// Keeps an uploaded CSV and zip on disk between the preview and the import, under App_Data/imports/{batch}.
/// A batch id is 32 random hex characters: unguessable, and safe to use as a folder name. Batches older than
/// a day are deleted whenever a new one is staged.
/// </summary>
public sealed partial class ImportStaging(IHostEnvironment environment, TimeProvider clock)
{
    private const string ZipName = "files.zip";
    private static readonly TimeSpan MaxAge = TimeSpan.FromDays(1);

    private readonly string _root = Path.Combine(environment.ContentRootPath, "App_Data", "imports");

    /// <summary>Saves the uploads and returns the new batch id.</summary>
    /// <exception cref="InvalidDataException">The zip can't be opened.</exception>
    public async Task<string> SaveAsync(ImportKind kind, IFormFile csv, IFormFile? zip, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(csv);
        DeleteExpired();

        var batch = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        var folder = Directory.CreateDirectory(Path.Combine(_root, batch)).FullName;
        try
        {
            await CopyAsync(csv, Path.Combine(folder, CsvName(kind)), cancellationToken);
            if (zip is not null)
            {
                var zipPath = Path.Combine(folder, ZipName);
                await CopyAsync(zip, zipPath, cancellationToken);
                using var check = ZipFile.OpenRead(zipPath); // throws InvalidDataException for a non-zip
            }
        }
        catch
        {
            Directory.Delete(folder, recursive: true);
            throw;
        }

        return batch;
    }

    public bool Exists(string? batch) => KindOf(batch) is not null;

    /// <summary>What the batch's CSV holds (its file name says), or null when there is no such batch.</summary>
    public ImportKind? KindOf(string? batch)
    {
        if (!IsBatchId(batch))
        {
            return null;
        }

        foreach (var kind in Enum.GetValues<ImportKind>())
        {
            if (File.Exists(Path.Combine(_root, batch!, CsvName(kind))))
            {
                return kind;
            }
        }

        return null;
    }

    public Stream OpenCsv(string batch) =>
        File.OpenRead(Path.Combine(Folder(batch), CsvName(KindOf(batch) ?? throw new FileNotFoundException($"No batch {batch}."))));

    /// <summary>The PDFs of the batch: its zip, or no files at all when none was uploaded.</summary>
    public ZipFileSource OpenFiles(string batch)
    {
        var zipPath = Path.Combine(Folder(batch), ZipName);
        return File.Exists(zipPath) ? ZipFileSource.Open(zipPath) : ZipFileSource.Empty;
    }

    public void Delete(string batch)
    {
        var folder = Folder(batch);
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private string Folder(string batch) =>
        IsBatchId(batch) ? Path.Combine(_root, batch) : throw new ArgumentException("Not a batch id.", nameof(batch));

    private void DeleteExpired()
    {
        if (!Directory.Exists(_root))
        {
            return;
        }

        var cutoff = clock.GetUtcNow().UtcDateTime - MaxAge;
        foreach (var folder in new DirectoryInfo(_root).EnumerateDirectories())
        {
            if (IsBatchId(folder.Name) && folder.CreationTimeUtc < cutoff)
            {
                folder.Delete(recursive: true);
            }
        }
    }

    private static async Task CopyAsync(IFormFile upload, string path, CancellationToken cancellationToken)
    {
        var target = File.Create(path);
        await using (target.ConfigureAwait(false))
        {
            await upload.CopyToAsync(target, cancellationToken);
        }
    }

    private static string CsvName(ImportKind kind) => kind == ImportKind.Resources ? "resources.csv" : "questions.csv";

    private static bool IsBatchId(string? value) => value is not null && BatchId().IsMatch(value);

    [GeneratedRegex("^[0-9a-f]{32}$", RegexOptions.CultureInvariant)]
    private static partial Regex BatchId();
}
