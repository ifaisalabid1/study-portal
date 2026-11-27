using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

using StudyPortal.Application.Content;
using StudyPortal.Application.Files;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;

namespace StudyPortal.Web.Pages.Admin.Resources;

// Razor Pages only honour these limits on the class. Kestrel's default body limit is ~30 MB; Cloudflare's
// free plan stops at 100 MB per request, so one request can carry two maximum-size PDFs.
[RequestSizeLimit(MaxRequestBytes)]
[RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
public sealed class FilesModel(IResourceAdminQueries queries, IResourceFileEditor editor) : PageModel
{
    public const long MaxRequestBytes = 100_000_000;

    public ResourceForEdit Resource { get; private set; } = null!;
    public IReadOnlyList<ResourceFileRow> Files { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        var resource = await queries.GetAsync(id, cancellationToken);
        if (resource is null)
        {
            return NotFound();
        }

        Resource = resource;
        Files = await queries.GetFilesAsync(id, cancellationToken);
        return Page();
    }

    public async Task<IActionResult> OnPostUploadAsync(int id, List<IFormFile> uploads, CancellationToken cancellationToken)
    {
        if (uploads.Count == 0)
        {
            ErrorMessage = "Choose at least one PDF.";
            return RedirectToPage(new { id });
        }

        // Each file is saved on its own: one bad PDF doesn't stop the others.
        var added = new List<string>();
        var errors = new List<string>();
        foreach (var upload in uploads)
        {
            try
            {
                // Uploads over 64 KB are buffered to a temp file by ASP.NET Core; the stream is seekable either way.
                await using var stream = upload.OpenReadStream();
                await editor.AttachAsync(id, upload.FileName, stream, cancellationToken);
                added.Add(upload.FileName);
            }
            catch (Exception ex) when (ex is DomainException or FileStorageException)
            {
                errors.Add(ex.Message);
            }
        }

        StatusMessage = added.Count > 0 ? $"Uploaded {string.Join(", ", added)}." : null;
        ErrorMessage = errors.Count > 0 ? string.Join(" ", errors) : null;
        return RedirectToPage(new { id });
    }

    public Task<IActionResult> OnPostRemoveAsync(int id, int fileId, CancellationToken cancellationToken) =>
        RunAsync(id, () => editor.RemoveAsync(id, fileId, cancellationToken), "File removed.");

    public Task<IActionResult> OnPostMoveAsync(int id, int fileId, MoveDirection direction, CancellationToken cancellationToken) =>
        RunAsync(id, () => editor.MoveAsync(id, fileId, direction, cancellationToken), success: null);

    /// <summary>Post/Redirect/Get back to this page.</summary>
    private async Task<IActionResult> RunAsync(int id, Func<Task> action, string? success)
    {
        try
        {
            await action();
            StatusMessage = success;
        }
        catch (Exception ex) when (ex is DomainException or FileStorageException)
        {
            ErrorMessage = ex.Message;
        }

        return RedirectToPage(new { id });
    }
}
