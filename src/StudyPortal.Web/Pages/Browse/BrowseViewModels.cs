using StudyPortal.Application.Common;
using StudyPortal.Application.Content;
using StudyPortal.Application.Taxonomy;

namespace StudyPortal.Web.Pages.Browse;

public sealed record Crumb(string Name, string Url);

public sealed record TypeLink(ResourceTypeNode Type, string Url, int Count);

public sealed record ResourceLink(ResourceSummary Summary, string Url);

public sealed record CategoryHubView(
    CategoryNode Category,
    string? IntroHtml,
    IReadOnlyList<CategoryNode> Children,
    IReadOnlyList<TypeLink> Types);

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
