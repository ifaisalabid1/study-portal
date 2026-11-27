using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.OutputCaching;

using StudyPortal.Application.Taxonomy;
using StudyPortal.Web.Http;

namespace StudyPortal.Web.Pages;

[OutputCache(PolicyName = PublicPageCache.PolicyName)]
public sealed class IndexModel(ITaxonomyProvider taxonomy) : PageModel
{
    public IReadOnlyList<CategoryNode> Boards { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var snapshot = await taxonomy.GetAsync(cancellationToken);
        Boards = [.. snapshot.Roots.Where(b => snapshot.IsVisible(b.Id))];
    }
}
