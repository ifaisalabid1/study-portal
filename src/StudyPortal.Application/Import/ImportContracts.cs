namespace StudyPortal.Application.Import;

/// <summary>What the CSV holds. Each kind has its own importer, columns and template.</summary>
public enum ImportKind
{
    Resources,
    Questions,
}

/// <summary>
/// What to do with a CSV row that matches an existing item: a resource with the same URL, or a question with the
/// same text in the same chapter.
/// </summary>
public enum ExistingRowMode
{
    /// <summary>Leave the existing item alone.</summary>
    Skip,

    /// <summary>Overwrite it with the row's non-blank cells.</summary>
    Update,
}

/// <param name="DryRun">Validate and report what would happen, without writing anything.</param>
public sealed record ImportOptions(bool DryRun, ExistingRowMode Existing);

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

/// <param name="Row">Spreadsheet row number: the header is row 1, the first data row 2.</param>
/// <param name="Path">The public URL path it lives at, or the raw cells when they don't resolve.</param>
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