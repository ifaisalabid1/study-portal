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

/// <param name="Url">Where the stored PDF can be opened.</param>
/// <param name="PageCount">Null only for a file that was never processed.</param>
/// <param name="ThumbnailUrl">Page 1 as an image; null when the file was never processed.</param>
public sealed record ResourceFileRow(int Id, string FileName, long SizeBytes, int? PageCount, string Url, string? ThumbnailUrl);

/// <summary>Admin reads: every status, unlike <see cref="IContentQueries"/>.</summary>
public interface IResourceAdminQueries
{
    Task<PagedResult<ResourceAdminRow>> ListAsync(
        ResourceFilter filter, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<ResourceForEdit?> GetAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>The resource's files in download order.</summary>
    Task<IReadOnlyList<ResourceFileRow>> GetFilesAsync(int resourceId, CancellationToken cancellationToken = default);
}
