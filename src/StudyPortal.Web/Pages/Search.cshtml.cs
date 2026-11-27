using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

using StudyPortal.Application.Common;
using StudyPortal.Application.Search;
using StudyPortal.Web.Http;

namespace StudyPortal.Web.Pages;

/// <summary>/search?q=…: site search. Results pages are thin, changing content, so they are kept out of Google (noindex).</summary>
[EnableRateLimiting(RateLimits.Search)]
public sealed class SearchModel(ISearchQueries search) : PageModel
{
    public const int PageSize = 20;

    /// <summary>What the visitor typed (trimmed and cut to <see cref="SearchQuery.MaxLength"/>), shown back in the box.</summary>
    public string Query { get; private set; } = string.Empty;

    /// <summary>Null when nothing searchable was typed.</summary>
    public PagedResult<SearchHit>? Results { get; private set; }

    // "page" is a reserved route value in Razor Pages, so bind the query string explicitly.
    public async Task<IActionResult> OnGetAsync(
        [FromQuery(Name = "q")] string? q,
        [FromQuery(Name = "page")] int pageNumber = 1,
        CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1)
        {
            return NotFound();
        }

        Query = (q ?? string.Empty).Trim();
        if (Query.Length > SearchQuery.MaxLength)
        {
            Query = Query[..SearchQuery.MaxLength];
        }

        if (SearchQuery.ToFts5(Query) is { } ftsQuery)
        {
            Results = await search.SearchAsync(ftsQuery, pageNumber, PageSize, cancellationToken);
            if (pageNumber > Results.TotalPages)
            {
                return NotFound();
            }
        }

        return Page();
    }

    public string PageUrl(int page) =>
        page == 1 ? $"/search?q={Uri.EscapeDataString(Query)}" : $"/search?q={Uri.EscapeDataString(Query)}&page={page}";
}