using StudyPortal.Domain.Common;

namespace StudyPortal.Application.Content;

/// <param name="Slug">Optional: built from <paramref name="Title"/> when blank.</param>
public sealed record NewResource(int CategoryId, int ResourceTypeId, string Title, string? Slug);

public sealed record ResourceChanges(
    int Id,
    int CategoryId,
    int ResourceTypeId,
    string Title,
    string Slug,
    int? Year,
    string Language,
    string? IntroHtml,
    string? BodyHtml,
    string? SeoTitle,
    string? SeoDescription);

/// <summary>
/// Admin writes to resources. HTML is sanitized before it is stored. Rule violations throw
/// <see cref="DomainException"/> with a message that is safe to show.
/// </summary>
public interface IResourceEditor
{
    /// <summary>Creates a draft. Returns its id.</summary>
    Task<int> CreateAsync(NewResource resource, CancellationToken cancellationToken = default);

    /// <summary>A new category, type or slug moves the URL; a public old URL gets a 301.</summary>
    Task UpdateAsync(ResourceChanges changes, CancellationToken cancellationToken = default);

    /// <summary>Published, back to Draft (404 while hidden), or Archived (a public URL then answers 410).</summary>
    Task SetStatusAsync(int id, ContentStatus status, CancellationToken cancellationToken = default);
}
