using StudyPortal.Application.Common;
using StudyPortal.Application.Content;
using StudyPortal.Application.Questions;
using StudyPortal.Application.Taxonomy;

namespace StudyPortal.Web.Pages.Browse;

public sealed record Crumb(string Name, string Url);

public sealed record TypeLink(ResourceTypeNode Type, string Url, int Count);

public sealed record ResourceLink(ResourceSummary Summary, string Url);

/// <param name="Mcq">The chapter's practice page, when it has published questions.</param>
public sealed record CategoryHubView(
    CategoryNode Category,
    string? IntroHtml,
    IReadOnlyList<CategoryNode> Children,
    IReadOnlyList<TypeLink> Types,
    McqLink? Mcq);

public sealed record McqLink(string Url, int Count);

/// <param name="Url">The page without query string: /…/chapter/mcq.</param>
/// <param name="Check">The answer this request checked, if it is on this page.</param>
public sealed record McqPageView(
    CategoryNode Chapter,
    string Url,
    PagedResult<PracticeQuestion> Questions,
    McqCheck? Check)
{
    /// <summary>The page's own URL, for links and forms: ?page=n only after page 1.</summary>
    public string PageUrl => Questions.Page == 1 ? Url : $"{Url}?page={Questions.Page}";
}

/// <param name="Result">Null when nothing was picked: the page asks for an answer instead of revealing it.</param>
public sealed record McqCheck(int QuestionId, IReadOnlySet<int> Selected, AnswerCheck? Result);

public sealed record ResourceListingView(
    CategoryNode Category,
    ResourceTypeNode Type,
    string Url,
    PagedResult<ResourceLink> Results);

public sealed record ResourceDetailView(
    CategoryNode Category,
    ResourceTypeNode Type,
    string ListingUrl,
    ResourceDetails Resource);
