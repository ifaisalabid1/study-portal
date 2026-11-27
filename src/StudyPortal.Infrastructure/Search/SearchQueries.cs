using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Common;
using StudyPortal.Application.Search;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Search;

internal sealed class SearchQueries(AppDbContext db, ITaxonomyProvider taxonomy) : ISearchQueries
{
    private const int MaxPageSize = 50;
    private const string Separator = " › ";

    public async Task<PagedResult<SearchHit>> SearchAsync(
        string ftsQuery, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ftsQuery);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var start = SearchHighlight.Start.ToString();
        var end = SearchHighlight.End.ToString();

        // bm25 weights follow the column order: a match in the title counts 10×, in the context (category names) 4×.
        // Lower bm25 is better. Visibility can't be checked in SQL (it lives in the taxonomy), so take the best
        // candidates and filter them in memory.
        var candidates = await db.Database
            .SqlQuery<SearchRow>(
                $"""
                SELECT rowid AS RowId, CategoryId, ResourceTypeId, Slug,
                       highlight(SearchIndex, 0, {start}, {end}) AS Title,
                       snippet(SearchIndex, 2, {start}, {end}, '…', 24) AS Snippet
                FROM SearchIndex
                WHERE SearchIndex MATCH {ftsQuery}
                ORDER BY bm25(SearchIndex, 10.0, 4.0, 1.0)
                LIMIT {SearchQuery.MaxResults}
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
        var hits = candidates.Select(row => ToHit(row, tree)).OfType<SearchHit>().ToList();

        var items = hits.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new PagedResult<SearchHit>(items, page, pageSize, hits.Count);
    }

    /// <summary>Null when the page isn't public (an unpublished category or ancestor) or no longer resolves.</summary>
    private static SearchHit? ToHit(SearchRow row, TaxonomySnapshot tree)
    {
        if (!tree.IsVisible(row.CategoryId) || tree.FindById(row.CategoryId) is not { } category)
        {
            return null;
        }

        var chain = tree.GetAncestorsAndSelf(category.Id).Select(c => c.Name);

        if ((SearchKind)(row.RowId & 7) == SearchKind.Category)
        {
            return new SearchHit(SearchKind.Category, category.Url, string.Join(Separator, chain.SkipLast(1)), row.Title, row.Snippet);
        }

        if (row.ResourceTypeId is not { } typeId || row.Slug is null || tree.FindResourceType(typeId) is not { } type)
        {
            return null;
        }

        return new SearchHit(
            SearchKind.Resource,
            $"{category.Url}/{type.Slug}/{row.Slug}",
            string.Join(Separator, chain.Append(type.Name)),
            row.Title,
            row.Snippet);
    }

    // Column names match the SELECT aliases above.
    private sealed record SearchRow(long RowId, int CategoryId, int? ResourceTypeId, string? Slug, string Title, string Snippet);
}