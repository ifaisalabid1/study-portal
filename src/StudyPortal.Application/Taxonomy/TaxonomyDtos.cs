using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Application.Taxonomy;

/// <summary>One taxonomy node, without its (large) intro HTML. Lives in memory.</summary>
public sealed record CategoryNode(
    int Id,
    int? ParentId,
    CategoryKind Kind,
    string Name,
    string Slug,
    string Path,
    int Depth,
    int SortOrder,
    bool IsPublished,
    string? SeoTitle,
    string? SeoDescription,
    DateTime UpdatedAt)
{
    /// <summary>Absolute URL path, e.g. "/cbse/class-10/science".</summary>
    public string Url => "/" + Path;
}

public sealed record ResourceTypeNode(int Id, string Name, string Slug, int SortOrder);