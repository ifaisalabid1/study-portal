using Microsoft.AspNetCore.Mvc;

using StudyPortal.Application.Taxonomy;

namespace StudyPortal.Web.ViewComponents;

/// <summary>Top-level boards and exams in the header. Read from the in-memory snapshot: no query.</summary>
public sealed class BoardNavViewComponent(ITaxonomyProvider taxonomy) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var tree = await taxonomy.GetAsync(HttpContext.RequestAborted);
        IReadOnlyList<CategoryNode> roots = [.. tree.Roots.Where(r => tree.IsVisible(r.Id))];
        return View(roots);
    }
}