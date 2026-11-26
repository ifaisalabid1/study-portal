using StudyPortal.Domain.Common;

namespace StudyPortal.Domain.Taxonomy;

/// <summary>
/// One node of the taxonomy tree (board → class → subject → chapter).
/// <see cref="Path"/> is materialised ("cbse/class-10/science") for one-query URL lookups.
/// </summary>
public sealed class Category : AuditableEntity
{
    public const int NameMaxLength = 150;
    public const int PathMaxLength = 500;
    public const int SeoTitleMaxLength = 120;
    public const int SeoDescriptionMaxLength = 320;

    private readonly List<Category> _children = [];

    public int? ParentId { get; private set; }
    public Category? Parent { get; private set; }
    public IReadOnlyCollection<Category> Children => _children.AsReadOnly();

    public CategoryKind Kind { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public Slug Slug { get; private set; } = null!;
    public string Path { get; private set; } = string.Empty;
    public int Depth { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsPublished { get; private set; }

    public string? IntroHtml { get; private set; }
    public string? SeoTitle { get; private set; }
    public string? SeoDescription { get; private set; }

    private Category() { } // EF Core

    private Category(CategoryKind kind, string name, Slug slug, Category? parent, int sortOrder)
    {
        if (!CategoryKindRules.IsValidParent(kind, parent?.Kind))
        {
            throw new DomainException(
                $"A {kind} cannot be placed under {(parent is null ? "the root" : $"a {parent.Kind}")}.");
        }

        Kind = kind;
        Parent = parent;
        Slug = slug;
        SortOrder = sortOrder;
        Rename(name);
        RefreshPath();
    }

    public static Category CreateRoot(CategoryKind kind, string name, Slug slug, int sortOrder = 0) =>
        new(kind, name, slug, parent: null, sortOrder);

    public Category AddChild(CategoryKind kind, string name, Slug slug, int sortOrder = 0)
    {
        if (_children.Any(c => c.Slug == slug))
        {
            throw new DomainException($"'{Name}' already has a child with the slug '{slug}'.");
        }

        var child = new Category(kind, name, slug, this, sortOrder);
        _children.Add(child);
        return child;
    }

    public void Rename(string name) => Name = Guard.Required(name, NameMaxLength);

    /// <summary>
    /// Changes the slug and returns the old path, so the caller can add a redirect when the
    /// category was published. Descendants must call <see cref="RefreshPath"/> afterwards.
    /// Requires <see cref="Parent"/> to be loaded.
    /// </summary>
    public string ChangeSlug(Slug newSlug)
    {
        ArgumentNullException.ThrowIfNull(newSlug);
        var oldPath = Path;
        Slug = newSlug;
        RefreshPath();
        return oldPath;
    }

    /// <summary>Recomputes Path and Depth from the parent. Requires <see cref="Parent"/> to be loaded.</summary>
    public void RefreshPath()
    {
        if (ParentId is not null && Parent is null)
        {
            throw new InvalidOperationException($"Parent of category {Id} must be loaded to compute its path.");
        }

        Path = Parent is null ? Slug.Value : $"{Parent.Path}/{Slug.Value}";
        Depth = Parent is null ? 0 : Parent.Depth + 1;

        if (Path.Length > PathMaxLength)
        {
            throw new DomainException($"The URL path '{Path}' is too long.");
        }
    }

    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;

    public void UpdateContent(string? introHtml, string? seoTitle, string? seoDescription)
    {
        IntroHtml = Guard.OptionalHtml(introHtml);
        SeoTitle = Guard.Optional(seoTitle, SeoTitleMaxLength);
        SeoDescription = Guard.Optional(seoDescription, SeoDescriptionMaxLength);
    }

    public void Publish() => IsPublished = true;

    public void Unpublish() => IsPublished = false;
}
