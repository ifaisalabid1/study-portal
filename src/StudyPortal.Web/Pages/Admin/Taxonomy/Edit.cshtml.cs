using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;

namespace StudyPortal.Web.Pages.Admin.Taxonomy;

public sealed class EditModel(ITaxonomyProvider taxonomy, ICategoryEditor editor) : PageModel
{
    [BindProperty]
    public CategoryInput Input { get; set; } = new();

    public CategoryNode Category { get; private set; } = null!;

    public string? ErrorMessage { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        if (!await LoadAsync(id, cancellationToken))
        {
            return NotFound();
        }

        Input = new CategoryInput
        {
            Name = Category.Name,
            Slug = Category.Slug,
            IntroHtml = await editor.GetIntroHtmlAsync(id, cancellationToken),
            SeoTitle = Category.SeoTitle,
            SeoDescription = Category.SeoDescription,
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

        try
        {
            await editor.UpdateAsync(
                new CategoryChanges(id, Input.Name, Input.Slug!, Input.IntroHtml, Input.SeoTitle, Input.SeoDescription), cancellationToken);
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }

        var saved = (await taxonomy.GetAsync(cancellationToken)).FindById(id);
        StatusMessage = saved is not null && saved.Path != Category.Path
            ? $"Saved. The URL is now {saved.Url}; links to {Category.Url} keep working."
            : "Saved.";

        return RedirectToPage("Index", new { parent = Category.ParentId });
    }

    private async Task<bool> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var node = (await taxonomy.GetAsync(cancellationToken)).FindById(id);
        if (node is null)
        {
            return false;
        }

        Category = node;
        return true;
    }
}
