using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;

using StudyPortal.Application.Content;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;

namespace StudyPortal.Web.Pages.Admin.Resources;

/// <summary>Step one: where it lives and what it's called. Content is added on the Edit page.</summary>
public sealed class CreateModel(ITaxonomyProvider taxonomy, IResourceEditor editor) : PageModel
{
    [BindProperty]
    public ResourceInput Input { get; set; } = new();

    public IReadOnlyList<SelectListItem> CategoryItems { get; private set; } = [];
    public IReadOnlyList<SelectListItem> TypeItems { get; private set; } = [];
    public string? ErrorMessage { get; private set; }

    [TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(int? category, CancellationToken cancellationToken)
    {
        Input.CategoryId = category;
        await LoadAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        int id;
        try
        {
            id = await editor.CreateAsync(
                new NewResource(Input.CategoryId!.Value, Input.ResourceTypeId!.Value, Input.Title, Input.Slug), cancellationToken);
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
            return Page();
        }

        StatusMessage = "Draft created. Add an intro and the content, then publish.";
        return RedirectToPage("Edit", new { id });
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var tree = await taxonomy.GetAsync(cancellationToken);
        CategoryItems = AdminSelectLists.Categories(tree, resourceParentsOnly: true);
        TypeItems = AdminSelectLists.ResourceTypes(tree);
    }
}