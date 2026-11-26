using StudyPortal.Application.Common;

namespace StudyPortal.Application.Content;

/// <summary>Read-only queries for public pages. Implementations only return published content.</summary>
public interface IContentQueries
{
    /// <param name="categoryIds">The category and its descendants (from the taxonomy snapshot).</param>
    Task<CategoryContent> GetCategoryContentAsync(
        int categoryId, IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default);

    Task<PagedResult<ResourceSummary>> ListResourcesAsync(
        IReadOnlyCollection<int> categoryIds,
        int? resourceTypeId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ResourceDetails?> GetResourceAsync(
        int categoryId, int resourceTypeId, string slug, CancellationToken cancellationToken = default);
}