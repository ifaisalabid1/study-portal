using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Web.Pages.Admin.Taxonomy;

/// <summary>One level of the tree at a time: /admin/taxonomy (boards) or ?parent=12 (its children).</summary>
public sealed class IndexModel(ITaxonomyProvider taxonomy, ICategoryEditor editor) : PageModel
{
    public TaxonomySnapshot Tree { get; private set; } = null!;
    public CategoryNode? Parent { get; private set; }
    public IReadOnlyList<CategoryNode> Ancestors { get; private set; } = [];
    public IReadOnlyList<CategoryNode> Children { get; private set; } = [];
    public IReadOnlyList<CategoryKind> AllowedKinds { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    [TempData]
    public string? ErrorMessage { get; set; }

    public async Task<IActionResult> OnGetAsync(int? parent, CancellationToken cancellationToken)
    {
        Tree = await taxonomy.GetAsync(cancellationToken);

        if (parent is { } parentId)
        {
            Parent = Tree.FindById(parentId);
            if (Parent is null)
            {
                return NotFound();
            }

            Ancestors = Tree.GetAncestorsAndSelf(parentId);
        }

        Children = Parent is null ? Tree.Roots : Tree.GetChildren(Parent.Id);
        AllowedKinds = CategoryKindRules.AllowedChildKinds(Parent?.Kind);
        return Page();
    }

    public Task<IActionResult> OnPostMoveAsync(int id, MoveDirection direction, CancellationToken cancellationToken) =>
        RunAsync(id, () => editor.MoveAsync(id, direction, cancellationToken), cancellationToken);

    public Task<IActionResult> OnPostPublishAsync(int id, bool published, CancellationToken cancellationToken) =>
        RunAsync(id, () => editor.SetPublishedAsync(id, published, cancellationToken), cancellationToken);

    /// <summary>Post/Redirect/Get back to the same level. htmx follows the redirect and swaps in #children.</summary>
    private async Task<IActionResult> RunAsync(int id, Func<Task> action, CancellationToken cancellationToken)
    {
        var node = (await taxonomy.GetAsync(cancellationToken)).FindById(id);
        if (node is null)
        {
            return NotFound();
        }

        try
        {
            await action();
        }
        catch (DomainException ex)
        {
            ErrorMessage = ex.Message;
        }

        return RedirectToPage(new { parent = node.ParentId });
    }
}