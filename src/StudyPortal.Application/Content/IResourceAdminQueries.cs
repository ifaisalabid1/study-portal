using StudyPortal.Application.Common;
using StudyPortal.Domain.Common;

namespace StudyPortal.Application.Content;

/// <param name="CategoryId">Includes everything below it: a subject also matches its chapters' resources.</param>
public sealed record ResourceFilter(int? CategoryId, int? ResourceTypeId, ContentStatus? Status, string? Search);

public sealed record ResourceAdminRow(
    int Id,
    string Title,
    string Slug,
    int CategoryId,
    int ResourceTypeId,
    ContentStatus Status,
    int? Year,
    DateTime UpdatedAt);

public sealed record ResourceForEdit(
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
    string? SeoDescription,
    ContentStatus Status,
    DateTime? PublishedAt,
    int FileCount);

/// <summary>Admin reads: every status, unlike <see cref="IContentQueries"/>.</summary>
public interface IResourceAdminQueries
{
    Task<PagedResult<ResourceAdminRow>> ListAsync(
        ResourceFilter filter, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<ResourceForEdit?> GetAsync(int id, CancellationToken cancellationToken = default);
}
