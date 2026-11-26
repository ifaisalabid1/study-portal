using Microsoft.AspNetCore.Mvc.RazorPages;
using StudyPortal.Application.Taxonomy;

namespace StudyPortal.Web.Pages;

public sealed class IndexModel(ITaxonomyProvider taxonomy) : PageModel
{
    public IReadOnlyList<CategoryNode> Boards { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var snapshot = await taxonomy.GetAsync(cancellationToken);
        Boards = [.. snapshot.Roots.Where(b => snapshot.IsVisible(b.Id))];
    }
}
