using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Web.Pages.Admin.Taxonomy;

/// <summary>/admin/taxonomy/create?parent=12&amp;kind=Chapter (no parent = a new board or exam).</summary>
public sealed class CreateModel(ITaxonomyProvider taxonomy, ICategoryEditor editor) : PageModel
{
    [BindProperty]
    public CategoryInput Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public int? Parent { get; set; }

    [BindProperty(SupportsGet = true)]
    public CategoryKind Kind { get; set; }

    public CategoryNode? ParentNode { get; private set; }

    public string? ErrorMessage { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken) =>
        await LoadAsync(cancellationToken) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!await LoadAsync(cancellationToken))
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        try
        {
            await editor.CreateAsync(new NewCategory(Parent, Kind, Input.Name, Input.Slug), cancellationToken);
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }

        StatusMessage = $"Added '{Input.Name.Trim()}' as a draft. Publish it when it's ready.";
        return RedirectToPage("Index", new { parent = Parent });
    }

    /// <summary>False when the parent is gone or can't hold this kind (a hand-edited URL).</summary>
    private async Task<bool> LoadAsync(CancellationToken cancellationToken)
    {
        if (Parent is { } parentId)
        {
            ParentNode = (await taxonomy.GetAsync(cancellationToken)).FindById(parentId);
            if (ParentNode is null)
            {
                return false;
            }
        }

        return CategoryKindRules.AllowedChildKinds(ParentNode?.Kind).Contains(Kind);
    }
}
