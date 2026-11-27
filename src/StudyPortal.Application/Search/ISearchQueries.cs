using StudyPortal.Application.Common;

namespace StudyPortal.Application.Search;

/// <summary>
/// Wraps the matched words in <see cref="SearchHit.TitleHighlighted"/> and <see cref="SearchHit.Snippet"/>.
/// Unicode private-use characters, so they can't clash with real text and survive until the view turns them into &lt;mark&gt;.
/// </summary>
public static class SearchHighlight
{
    public const char Start = '\uE000';
    public const char End = '\uE001';
}

/// <param name="Trail">Where the page sits: "CBSE › Class 10 › Science › NCERT Solutions".</param>
/// <param name="TitleHighlighted">The title with matches between <see cref="SearchHighlight"/> markers. Plain text: encode it.</param>
/// <param name="Snippet">A short extract of the body around the matches, marked the same way. Empty when there is no body.</param>
public sealed record SearchHit(SearchKind Kind, string Url, string Trail, string TitleHighlighted, string Snippet);

/// <summary>Public site search: only pages a visitor could open are returned.</summary>
public interface ISearchQueries
{
    /// <summary>
    /// Best matches first. Only the top <see cref="SearchQuery.MaxResults"/> are considered, so very broad queries are cut off.
    /// </summary>
    /// <param name="ftsQuery">A query built by <see cref="SearchQuery.ToFts5"/>.</param>
    Task<PagedResult<SearchHit>> SearchAsync(string ftsQuery, int page, int pageSize, CancellationToken cancellationToken = default);
}