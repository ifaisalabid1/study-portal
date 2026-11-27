using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

using StudyPortal.Application.Content;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;

namespace StudyPortal.Web.Pages.Admin.Resources;

public sealed class EditModel(ITaxonomyProvider taxonomy, IResourceAdminQueries queries, IResourceEditor editor) : PageModel
{
    [BindProperty]
    public ResourceInput Input { get; set; } = new();

    /// <summary>The saved state (status, URL), not what was just posted.</summary>
    public ResourceForEdit Resource { get; private set; } = null!;

    /// <summary>The public URL when anyone can open it right now, otherwise null.</summary>
    public string? LiveUrl { get; private set; }

    public IReadOnlyList<SelectListItem> CategoryItems { get; private set; } = [];
    public IReadOnlyList<SelectListItem> TypeItems { get; private set; } = [];
    public string? ErrorMessage { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        Input = new ResourceInput
        {
            CategoryId = Resource.CategoryId,
            ResourceTypeId = Resource.ResourceTypeId,
            Title = Resource.Title,
            Slug = Resource.Slug,
            Year = Resource.Year,
            Language = Resource.Language,
            IntroHtml = Resource.IntroHtml,
            BodyHtml = Resource.BodyHtml,
            SeoTitle = Resource.SeoTitle,
            SeoDescription = Resource.SeoDescription,
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(Input.Slug))
        {
            ModelState.AddModelError("Input.Slug", "The Slug field is required.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var oldUrl = LiveUrl;
        try
        {
            await editor.UpdateAsync(
                new ResourceChanges(
                    id,
                    Input.CategoryId!.Value,
                    Input.ResourceTypeId!.Value,
                    Input.Title,
                    Input.Slug!,
                    Input.Year,
                    Input.Language,
                    Input.IntroHtml,
                    Input.BodyHtml,
                    Input.SeoTitle,
                    Input.SeoDescription),
                cancellationToken);
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }

        await LoadAsync(id, cancellationToken);
        StatusMessage = oldUrl is not null && LiveUrl is not null && oldUrl != LiveUrl
            ? $"Saved. The URL is now {LiveUrl}; links to {oldUrl} keep working."
            : "Saved.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostStatusAsync(int id, ContentStatus status, CancellationToken cancellationToken)
    {
        try
        {
            await editor.SetStatusAsync(id, status, cancellationToken);
            StatusMessage = status switch
            {
                ContentStatus.Published => "Published.",
                ContentStatus.Archived => "Archived. Its public URL now answers 410 Gone.",
                _ => "Moved back to draft. It's hidden from the public.",
            };
        }
        catch (DomainException ex)
        {
            // Shown after the redirect: the form isn't re-rendered for a status change.
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToPage(new { id });
    }

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var resource = await queries.GetAsync(id, cancellationToken);
        if (resource is null)
        {
            return false;
        }

        Resource = resource;
        var tree = await taxonomy.GetAsync(cancellationToken);
        CategoryItems = AdminSelectLists.Categories(tree, resourceParentsOnly: true);
        TypeItems = AdminSelectLists.ResourceTypes(tree);
        ErrorMessage ??= TempData["ErrorMessage"] as string;

        var category = tree.FindById(resource.CategoryId);
        var type = tree.FindResourceType(resource.ResourceTypeId);
        LiveUrl = resource.Status == ContentStatus.Published && category is not null && type is not null && tree.IsVisible(category.Id)
            ? $"{category.Url}/{type.Slug}/{resource.Slug}"
            : null;
        return true;
    }
}