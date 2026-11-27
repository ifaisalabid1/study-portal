using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Common;
using StudyPortal.Application.Content;
using StudyPortal.Application.Files;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Content;

internal sealed class ResourceAdminQueries(AppDbContext db, ITaxonomyProvider taxonomy, IFileStorage storage) : IResourceAdminQueries
{
    private const int MaxPageSize = 100;

    public async Task<PagedResult<ResourceAdminRow>> ListAsync(
        ResourceFilter filter, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = db.Resources.AsNoTracking();

        if (filter.CategoryId is { } categoryId)
        {
            var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
            var ids = tree.GetSelfAndDescendantIds(categoryId, visibleOnly: false);
            query = query.Where(r => ids.Contains(r.CategoryId));
        }

        if (filter.ResourceTypeId is { } typeId)
        {
            query = query.Where(r => r.ResourceTypeId == typeId);
        }

        if (filter.Status is { } status)
        {
            query = query.Where(r => r.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            // LIKE is case-insensitive for ASCII in SQLite. Escape the user's own % and _.
            var pattern = "%" + filter.Search.Trim()
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal) + "%";
            query = query.Where(r => EF.Functions.Like(r.Title, pattern, "\\"));
        }

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        var items = await query
            .OrderByDescending(r => r.UpdatedAt)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new ResourceAdminRow(
                r.Id, r.Title, r.Slug.Value, r.CategoryId, r.ResourceTypeId, r.Status, r.Year, r.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<ResourceAdminRow>(items, page, pageSize, total);
    }

    public Task<ResourceForEdit?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        db.Resources
            .AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new ResourceForEdit(
                r.Id,
                r.CategoryId,
                r.ResourceTypeId,
                r.Title,
                r.Slug.Value,
                r.Year,
                r.Language,
                r.IntroHtml,
                r.BodyHtml,
                r.SeoTitle,
                r.SeoDescription,
                r.Status,
                r.PublishedAt,
                r.Files.Count))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ResourceFileRow>> GetFilesAsync(int resourceId, CancellationToken cancellationToken = default)
    {
        var files = await db.ResourceFiles
            .AsNoTracking()
            .Where(f => f.ResourceId == resourceId)
            .OrderBy(f => f.SortOrder)
            .ThenBy(f => f.Id)
            .Select(f => new { f.Id, f.FileName, f.SizeBytes, f.PageCount, f.StorageKey, f.ThumbnailKey })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return files.ConvertAll(f => new ResourceFileRow(
                   f.Id,
                   f.FileName,
                   f.SizeBytes,
                   f.PageCount,
                   storage.GetPublicUrl(f.StorageKey),
                   f.ThumbnailKey is null ? null : storage.GetPublicUrl(f.ThumbnailKey)));
    }
}
