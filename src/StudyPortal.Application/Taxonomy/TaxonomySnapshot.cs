using System.Collections.Frozen;

namespace StudyPortal.Application.Taxonomy;

/// <summary>
/// An immutable, in-memory copy of the whole taxonomy tree and the resource types.
/// Built once and shared by every request, so menus, breadcrumbs and URL lookups cost no database query.
/// </summary>
public sealed class TaxonomySnapshot
{
    private readonly FrozenDictionary<int, CategoryNode> _byId;
    private readonly FrozenDictionary<string, CategoryNode> _byPath;
    private readonly FrozenDictionary<int, CategoryNode[]> _childrenByParent;
    private readonly FrozenDictionary<string, ResourceTypeNode> _typesBySlug;
    private readonly FrozenDictionary<int, ResourceTypeNode> _typesById;
    private readonly FrozenSet<int> _visible;
    private readonly CategoryNode[] _roots;

    public TaxonomySnapshot(IEnumerable<CategoryNode> categories, IEnumerable<ResourceTypeNode> resourceTypes)
    {
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(resourceTypes);

        var all = categories.ToList();
        _byId = all.ToFrozenDictionary(c => c.Id);
        _byPath = all.ToFrozenDictionary(c => c.Path, StringComparer.Ordinal);

        _roots = [.. all.Where(c => c.ParentId is null).OrderBy(c => c.SortOrder).ThenBy(c => c.Name)];
        _childrenByParent = all
            .Where(c => c.ParentId is not null)
            .GroupBy(c => c.ParentId!.Value)
            .ToFrozenDictionary(g => g.Key, g => g.OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToArray());

        // A node is publicly visible only if it and all its ancestors are published.
        var visible = new HashSet<int>();
        foreach (var node in all.OrderBy(c => c.Depth))
        {
            if (node.IsPublished && (node.ParentId is null || visible.Contains(node.ParentId.Value)))
            {
                visible.Add(node.Id);
            }
        }

        _visible = visible.ToFrozenSet();

        var types = resourceTypes.OrderBy(t => t.SortOrder).ToArray();
        ResourceTypes = types;
        _typesBySlug = types.ToFrozenDictionary(t => t.Slug, StringComparer.Ordinal);
        _typesById = types.ToFrozenDictionary(t => t.Id);
    }

    public IReadOnlyList<ResourceTypeNode> ResourceTypes { get; }

    public IReadOnlyList<CategoryNode> Roots => _roots;

    public CategoryNode? FindById(int id) => _byId.GetValueOrDefault(id);

    public CategoryNode? FindByPath(string path) => _byPath.GetValueOrDefault(path);

    public ResourceTypeNode? FindResourceType(string slug) => _typesBySlug.GetValueOrDefault(slug);

    public ResourceTypeNode? FindResourceType(int id) => _typesById.GetValueOrDefault(id);

    public bool IsVisible(int categoryId) => _visible.Contains(categoryId);

    public IReadOnlyList<CategoryNode> GetChildren(int parentId) =>
        _childrenByParent.TryGetValue(parentId, out var children) ? children : [];

    public IReadOnlyList<CategoryNode> GetVisibleChildren(int parentId) =>
        [.. GetChildren(parentId).Where(c => _visible.Contains(c.Id))];

    /// <summary>Root → … → node, for breadcrumbs.</summary>
    public IReadOnlyList<CategoryNode> GetAncestorsAndSelf(int id)
    {
        var chain = new List<CategoryNode>();
        for (var node = FindById(id); node is not null; node = node.ParentId is { } p ? FindById(p) : null)
        {
            chain.Add(node);
        }

        chain.Reverse();
        return chain;
    }

    /// <summary>The node and everything below it, e.g. a subject plus all its chapters.</summary>
    public IReadOnlyList<int> GetSelfAndDescendantIds(int id, bool visibleOnly = true)
    {
        var result = new List<int>();
        var stack = new Stack<int>();
        stack.Push(id);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (visibleOnly && !_visible.Contains(current))
            {
                continue;
            }

            result.Add(current);
            foreach (var child in GetChildren(current))
            {
                stack.Push(child.Id);
            }
        }

        return result;
    }
}