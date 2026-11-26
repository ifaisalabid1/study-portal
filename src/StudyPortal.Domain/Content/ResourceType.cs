using StudyPortal.Domain.Common;

namespace StudyPortal.Domain.Content;

/// <summary>A kind of resource: NCERT Solutions, Worksheets, Sample Papers, Notes …</summary>
public sealed class ResourceType : AuditableEntity
{
    public const int NameMaxLength = 80;

    public string Name { get; private set; } = string.Empty;
    public Slug Slug { get; private set; } = null!;
    public int SortOrder { get; private set; }

    private ResourceType() { } // EF Core

    public static ResourceType Create(string name, Slug slug, int sortOrder = 0)
    {
        ArgumentNullException.ThrowIfNull(slug);
        return new ResourceType { Name = Guard.Required(name, NameMaxLength), Slug = slug, SortOrder = sortOrder };
    }

    public void Rename(string name) => Name = Guard.Required(name, NameMaxLength);

    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;
}
