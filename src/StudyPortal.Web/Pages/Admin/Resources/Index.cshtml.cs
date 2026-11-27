using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.WebUtilities;

using StudyPortal.Application.Common;
using StudyPortal.Application.Content;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;

namespace StudyPortal.Web.Pages.Admin.Resources;

/// <summary>/admin/resources?category=&amp;type=&amp;status=&amp;q=&amp;page=. The filter form swaps #results with htmx.</summary>
public sealed class IndexModel(ITaxonomyProvider taxonomy, IResourceAdminQueries queries) : PageModel
{
    private const int PageSize = 25;

    [BindProperty(SupportsGet = true)]
    public int? Category { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? Type { get; set; }

    [BindProperty(SupportsGet = true)]
    public ContentStatus? Status { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Q { get; set; }

    public PagedResult<ResourceAdminRow> Results { get; private set; } = null!;
    public TaxonomySnapshot Tree { get; private set; } = null!;
    public IReadOnlyList<SelectListItem> CategoryItems { get; private set; } = [];
    public IReadOnlyList<SelectListItem> TypeItems { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    // "page" is a reserved route value in Razor Pages, so bind the query string explicitly.
    public async Task OnGetAsync(CancellationToken cancellationToken, [FromQuery(Name = "page")] int pageNumber = 1)
    {
        Tree = await taxonomy.GetAsync(cancellationToken);
        CategoryItems = AdminSelectLists.Categories(Tree, resourceParentsOnly: false);
        TypeItems = AdminSelectLists.ResourceTypes(Tree);

        Results = await queries.ListAsync(new ResourceFilter(Category, Type, Status, Q), pageNumber, PageSize, cancellationToken);
    }

    /// <summary>The current filters with another page number.</summary>
    public string PageUrl(int pageNumber)
    {
        var query = new Dictionary<string, string?>
        {
            ["category"] = Category?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["type"] = Type?.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["status"] = Status?.ToString(),
            ["q"] = Q,
            ["page"] = pageNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

        return QueryHelpers.AddQueryString(
            Url.Page("Index")!, query.Where(p => !string.IsNullOrEmpty(p.Value)));
    }
}