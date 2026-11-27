using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Common;
using StudyPortal.Application.Content;
using StudyPortal.Domain.Common;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Content;

internal sealed class ContentQueries(AppDbContext db) : IContentQueries
{
    private const int MaxPageSize = 100;

    public async Task<CategoryContent> GetCategoryContentAsync(
        int categoryId, IReadOnlyCollection<int> categoryIds, CancellationToken cancellationToken = default)
    {
        var intro = await db.Categories
            .AsNoTracking()
            .Where(c => c.Id == categoryId)
            .Select(c => c.IntroHtml)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        var counts = await db.Resources
            .AsNoTracking()
            .Where(r => r.Status == ContentStatus.Published && categoryIds.Contains(r.CategoryId))
            .GroupBy(r => r.ResourceTypeId)
            .Select(g => new { TypeId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.TypeId, x => x.Count, cancellationToken)
            .ConfigureAwait(false);

        return new CategoryContent(categoryId, intro, counts);
    }

    public async Task<PagedResult<ResourceSummary>> ListResourcesAsync(
        IReadOnlyCollection<int> categoryIds,
        int? resourceTypeId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = db.Resources
            .AsNoTracking()
            .Where(r => r.Status == ContentStatus.Published && categoryIds.Contains(r.CategoryId));

        if (resourceTypeId is { } typeId)
        {
            query = query.Where(r => r.ResourceTypeId == typeId);
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        var items = await query
            .OrderByDescending(r => r.Year)
            .ThenByDescending(r => r.PublishedAt)
            .ThenBy(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new ResourceSummary(
                r.Id,
                r.CategoryId,
                r.ResourceTypeId,
                r.Title,
                r.Slug.Value,
                r.Year,
                r.PublishedAt,
                r.UpdatedAt,
                r.Files.Count,
                r.Files
                    .Where(f => f.ThumbnailKey != null)
                    .OrderBy(f => f.SortOrder)
                    .Select(f => f.ThumbnailKey)
                    .FirstOrDefault()))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<ResourceSummary>(items, page, pageSize, total);
    }

    public async Task<ResourceDetails?> GetResourceAsync(
        int categoryId, int resourceTypeId, string slug, CancellationToken cancellationToken = default)
    {
        if (!Slug.TryParse(slug, out var parsed))
        {
            return null;
        }

        return await db.Resources
            .AsNoTracking()
            .Where(r => r.CategoryId == categoryId
                && r.ResourceTypeId == resourceTypeId
                && r.Slug == parsed
                && r.Status == ContentStatus.Published)
            .Select(r => new ResourceDetails(
                r.Id,
                r.CategoryId,
                r.ResourceTypeId,
                r.Title,
                r.Slug.Value,
                r.IntroHtml,
                r.BodyHtml,
                r.Language,
                r.Year,
                r.PublishedAt,
                r.UpdatedAt,
                r.SeoTitle,
                r.SeoDescription,
                r.Files
                    .OrderBy(f => f.SortOrder)
                    .Select(f => new ResourceFileDto(f.Id, f.StorageKey, f.FileName, f.SizeBytes, f.PageCount, f.ThumbnailKey))
                    .ToList()))
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
