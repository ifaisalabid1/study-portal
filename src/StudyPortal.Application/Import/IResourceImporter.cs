namespace StudyPortal.Application.Import;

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
        ImportOptions options,
        IProgress<ImportProgress>? progress = null,
        CancellationToken cancellationToken = default);
}
