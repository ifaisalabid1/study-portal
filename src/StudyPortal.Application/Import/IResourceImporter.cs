namespace StudyPortal.Application.Import;

/// <summary>What to do with a CSV row whose URL (category + type + slug) already belongs to a resource.</summary>
public enum ExistingResourceMode
{
    /// <summary>Leave the resource alone.</summary>
    Skip,

    /// <summary>Overwrite it with the row's non-blank cells and attach files it doesn't have yet.</summary>
    Update,
}

/// <param name="DryRun">Validate and report what would happen, without writing anything.</param>
public sealed record ResourceImportOptions(bool DryRun, ExistingResourceMode Existing);

public enum ImportOutcome
{
    Created,
    Updated,
    Skipped,

    /// <summary>The row breaks a rule. While any row is invalid, nothing is imported.</summary>
    Invalid,

    /// <summary>The row was valid but saving it failed, e.g. a PDF that can't be read.</summary>
    Failed,
}

/// <param name="Row">Spreadsheet row number: the header is row 1, the first resource row 2.</param>
/// <param name="Path">The resource URL path, or the raw cells when they don't resolve.</param>
public sealed record ImportRowResult(int Row, string Path, ImportOutcome Outcome, string? Message = null);

/// <param name="Applied">
/// False after a dry run or when a row was invalid; <see cref="Rows"/> then says what would have happened.
/// </param>
/// <param name="FileError">The CSV as a whole can't be used (missing columns, broken quoting). No rows then.</param>
public sealed record ImportReport(IReadOnlyList<ImportRowResult> Rows, bool Applied, string? FileError = null)
{
    public int Count(ImportOutcome outcome) => Rows.Count(row => row.Outcome == outcome);

    public bool Succeeded =>
        FileError is null && Rows.All(row => row.Outcome is not (ImportOutcome.Invalid or ImportOutcome.Failed));
}

/// <param name="Saved">Rows saved so far (created, updated or failed).</param>
/// <param name="ToSave">Rows that will be saved: every valid row that isn't skipped.</param>
/// <param name="Row">The row just saved; null for the first report, sent before any row is saved.</param>
public sealed record ImportProgress(int Saved, int ToSave, ImportRowResult? Row);

/// <summary>Where the PDF files named in the CSV come from: a folder for the CLI, an uploaded zip for a page.</summary>
public interface IImportFileSource
{
    /// <summary>Opens a file by the name used in the CSV, or returns null when there is no such file. The stream is seekable.</summary>
    Stream? TryOpen(string name);
}

public static class ResourceImportFormat
{
    /// <summary>The CSV header, in template order. Only the first three columns are required.</summary>
    public static IReadOnlyList<string> Columns { get; } =
        ["category", "type", "title", "slug", "year", "language", "status", "intro", "body", "files", "seo_title", "seo_description"];

    /// <summary>Separates several PDF names in the files column.</summary>
    public const char FileSeparator = '|';
}

/// <summary>
/// Bulk-creates resources from a CSV. Every row is validated first; rows are then saved one by one through
/// <c>IResourceEditor</c> and <c>IResourceFileEditor</c>, so the same rules, PDF processing and search indexing apply
/// as in the admin pages.
/// </summary>
public interface IResourceImporter
{
    /// <param name="progress">Told the row count once validation passes, then after every saved row.</param>
    Task<ImportReport> ImportAsync(
        Stream csv,
        IImportFileSource files,
        ResourceImportOptions options,
        IProgress<ImportProgress>? progress = null,
        CancellationToken cancellationToken = default);
}