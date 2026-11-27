using System.Text;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

using StudyPortal.Application.Import;
using StudyPortal.Web.Import;

namespace StudyPortal.Web.Pages.Admin.Import;

/// <summary>
/// /admin/import: upload a CSV (and a zip of its PDFs), check the dry-run report, then confirm. The import itself
/// runs in the background (<see cref="ImportWorker"/>); this page polls its progress.
/// </summary>
// Cloudflare's free plan stops at 100 MB per request (see Resources/Files).
[RequestSizeLimit(MaxRequestBytes)]
[RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
public sealed class IndexModel(ImportStaging staging, ImportScheduler scheduler, IResourceImporter importer) : PageModel
{
    public const long MaxRequestBytes = 100_000_000;

    /// <summary>The staged upload being previewed or imported.</summary>
    [BindProperty(SupportsGet = true)]
    public string? Batch { get; set; }

    /// <summary>Update resources whose URL already exists, instead of skipping them.</summary>
    [BindProperty(SupportsGet = true)]
    public bool Update { get; set; }

    public ImportReport? Preview { get; private set; }

    public ImportJobSnapshot? Job { get; private set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        if (Batch is null)
        {
            return Page();
        }

        if (scheduler.Find(Batch) is { } job)
        {
            Job = job.Snapshot();
            Update = job.Mode == ExistingResourceMode.Update;
            return Page();
        }

        if (!staging.Exists(Batch))
        {
            ErrorMessage = "That upload has expired or was already imported. Upload the files again.";
            return RedirectToPage(new { batch = (string?)null, update = (bool?)null });
        }

        // Re-checked on every visit, so the preview reflects the database as it is now.
        var csv = staging.OpenCsv(Batch);
        await using (csv.ConfigureAwait(false))
        {
            using var files = staging.OpenFiles(Batch);
            Preview = await importer.ImportAsync(csv, files, new ResourceImportOptions(DryRun: true, Mode), cancellationToken: cancellationToken);
        }

        return Page();
    }

    /// <summary>An empty CSV with the header row, to fill in a spreadsheet.</summary>
    public FileContentResult OnGetTemplate() =>
        File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(string.Join(',', ResourceImportFormat.Columns) + "\r\n")).ToArray(),
            "text/csv", "resources-template.csv");

    public async Task<IActionResult> OnPostPreviewAsync(IFormFile? csv, IFormFile? zip, CancellationToken cancellationToken)
    {
        if (csv is null || csv.Length == 0 || !HasExtension(csv, ".csv"))
        {
            ErrorMessage = "Choose the CSV file (.csv).";
            return RedirectToPage();
        }

        if (zip is { Length: 0 })
        {
            zip = null; // an empty file input
        }

        if (zip is not null && !HasExtension(zip, ".zip"))
        {
            ErrorMessage = "The PDFs must be uploaded as one .zip file.";
            return RedirectToPage();
        }

        try
        {
            var batch = await staging.SaveAsync(csv, zip, cancellationToken);
            return RedirectToPage(new { batch, update = Update });
        }
        catch (InvalidDataException)
        {
            ErrorMessage = $"'{Path.GetFileName(zip?.FileName)}' is not a valid zip file.";
            return RedirectToPage();
        }
    }

    public IActionResult OnPostImport()
    {
        if (!staging.Exists(Batch))
        {
            ErrorMessage = "That upload has expired or was already imported. Upload the files again.";
            return RedirectToPage(new { batch = (string?)null, update = (bool?)null });
        }

        scheduler.Enqueue(Batch!, Mode);
        return RedirectToPage(new { batch = Batch });
    }

    private ExistingResourceMode Mode => Update ? ExistingResourceMode.Update : ExistingResourceMode.Skip;

    private static bool HasExtension(IFormFile file, string extension) =>
        Path.GetExtension(file.FileName).Equals(extension, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Model of the _ImportRows partial.</summary>
/// <param name="Applied">False for a preview: outcomes read "would create" and so on.</param>
public sealed record ImportRowsView(IReadOnlyList<ImportRowResult> Rows, bool Applied)
{
    public static (string Label, string Badge) Describe(ImportOutcome outcome, bool applied) => (outcome, applied) switch
    {
        (ImportOutcome.Invalid, _) => ("Invalid", "badge-error"),
        (ImportOutcome.Failed, _) => ("Failed", "badge-error"),
        (ImportOutcome.Created, true) => ("Created", "badge-success"),
        (ImportOutcome.Updated, true) => ("Updated", "badge-info"),
        (ImportOutcome.Created, false) => ("Will create", "badge-success badge-outline"),
        (ImportOutcome.Updated, false) => ("Will update", "badge-info badge-outline"),
        _ => ("Skipped", "badge-ghost"),
    };
}