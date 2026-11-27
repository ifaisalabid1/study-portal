using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Application.Taxonomy;

/// <param name="Slug">Optional: built from <paramref name="Name"/> when blank.</param>
public sealed record NewCategory(int? ParentId, CategoryKind Kind, string Name, string? Slug);

public sealed record CategoryChanges(
    int Id, string Name, string Slug, string? IntroHtml, string? SeoTitle, string? SeoDescription);

public enum MoveDirection
{
    Up,
    Down,
}

/// <summary>
/// Admin writes to the taxonomy. Every method saves, refreshes the cached snapshot,
/// and throws <see cref="Domain.Common.DomainException"/> (safe to show) when a rule is broken.
/// </summary>
public interface ICategoryEditor
{
    /// <summary>For the edit form: the taxonomy snapshot leaves the (large) intro HTML out.</summary>
    Task<string?> GetIntroHtmlAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Creates an unpublished category at the end of its siblings. Returns its id.</summary>
    Task<int> CreateAsync(NewCategory category, CancellationToken cancellationToken = default);

    /// <summary>The intro HTML is sanitized. A slug change moves the whole subtree to the new URL and redirects the old one.</summary>
    Task UpdateAsync(CategoryChanges changes, CancellationToken cancellationToken = default);

    Task SetPublishedAsync(int id, bool published, CancellationToken cancellationToken = default);

    /// <summary>Swaps the category with its previous or next sibling. Does nothing at either end.</summary>
    Task MoveAsync(int id, MoveDirection direction, CancellationToken cancellationToken = default);
}
