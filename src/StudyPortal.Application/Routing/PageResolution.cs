using StudyPortal.Application.Content;
using StudyPortal.Application.Taxonomy;

namespace StudyPortal.Application.Routing;

/// <summary>What a public URL points to. Pattern-match on the subtype.</summary>
public abstract record PageResolution
{
    private PageResolution() { }

    /// <summary>/cbse, /cbse/class-10, /cbse/class-10/science, /…/chapter</summary>
    public sealed record CategoryPage(CategoryNode Category) : PageResolution;

    /// <summary>/cbse/class-10/science/worksheets</summary>
    public sealed record ResourceListingPage(CategoryNode Category, ResourceTypeNode ResourceType) : PageResolution;

    /// <summary>/cbse/class-10/science/worksheets/worksheet-1</summary>
    public sealed record ResourcePage(CategoryNode Category, ResourceTypeNode ResourceType, ResourceDetails Resource)
        : PageResolution;

    /// <summary>/…/chapter/mcq: the chapter's practice questions.</summary>
    public sealed record McqPage(CategoryNode Chapter) : PageResolution;

    public sealed record Redirect(string Location, bool Permanent) : PageResolution;

    public sealed record Gone : PageResolution;

    public sealed record NotFound : PageResolution;
}