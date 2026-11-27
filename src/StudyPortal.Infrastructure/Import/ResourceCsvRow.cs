using CsvHelper;

namespace StudyPortal.Infrastructure.Import;

/// <summary>
/// One CSV line, as text. Every cell is a string so that a bad year or status becomes a row error with a clear
/// message instead of a CsvHelper conversion exception. Header names match case-insensitively.
/// </summary>
[CsvRecord]
internal sealed partial class ResourceCsvRow
{
    /// <summary>Category path, e.g. "cbse/class-10/science" (a subject or a chapter).</summary>
    [CsvColumn("category")]
    public string Category { get; set; } = string.Empty;

    /// <summary>Resource type slug, e.g. "worksheets".</summary>
    [CsvColumn("type")]
    public string Type { get; set; } = string.Empty;

    [CsvColumn("title")]
    public string Title { get; set; } = string.Empty;

    [CsvColumn("slug", Optional = true)]
    public string? Slug { get; set; }

    [CsvColumn("year", Optional = true)]
    public string? Year { get; set; }

    [CsvColumn("language", Optional = true)]
    public string? Language { get; set; }

    /// <summary>"draft" or "published".</summary>
    [CsvColumn("status", Optional = true)]
    public string? Status { get; set; }

    /// <summary>HTML, or plain text where a blank line starts a new paragraph.</summary>
    [CsvColumn("intro", Optional = true)]
    public string? Intro { get; set; }

    [CsvColumn("body", Optional = true)]
    public string? Body { get; set; }

    /// <summary>PDF names relative to the files folder, separated by "|".</summary>
    [CsvColumn("files", Optional = true)]
    public string? Files { get; set; }

    [CsvColumn("seo_title", Optional = true)]
    public string? SeoTitle { get; set; }

    [CsvColumn("seo_description", Optional = true)]
    public string? SeoDescription { get; set; }

    /// <summary>Spreadsheets often export trailing ",,,," lines.</summary>
    public bool IsBlank() =>
        string.IsNullOrWhiteSpace(Category) && string.IsNullOrWhiteSpace(Type) && string.IsNullOrWhiteSpace(Title)
        && string.IsNullOrWhiteSpace(Slug) && string.IsNullOrWhiteSpace(Year) && string.IsNullOrWhiteSpace(Language)
        && string.IsNullOrWhiteSpace(Status) && string.IsNullOrWhiteSpace(Intro) && string.IsNullOrWhiteSpace(Body)
        && string.IsNullOrWhiteSpace(Files) && string.IsNullOrWhiteSpace(SeoTitle) && string.IsNullOrWhiteSpace(SeoDescription);
}
