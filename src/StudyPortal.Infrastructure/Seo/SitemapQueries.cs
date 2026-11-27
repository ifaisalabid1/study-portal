using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Seo;
using StudyPortal.Domain.Common;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Seo;

internal sealed class SitemapQueries(AppDbContext db) : ISitemapQueries
{
    public Task<int> CountPublishedResourcesAsync(CancellationToken cancellationToken = default) =>
        db.Resources.CountAsync(r => r.Status == ContentStatus.Published, cancellationToken);

    public async Task<IReadOnlyList<SitemapResource>> ListPublishedResourcesAsync(
        int skip, int take, CancellationToken cancellationToken = default) =>
        await db.Resources
            .AsNoTracking()
            .Where(r => r.Status == ContentStatus.Published)
            .OrderBy(r => r.Id)
            .Skip(skip)
            .Take(take)
            .Select(r => new SitemapResource(r.CategoryId, r.ResourceTypeId, r.Slug.Value, r.UpdatedAt))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<SitemapResourceGroup>> GetResourceGroupsAsync(CancellationToken cancellationToken = default) =>
        await db.Resources
            .AsNoTracking()
            .Where(r => r.Status == ContentStatus.Published)
            .GroupBy(r => new { r.CategoryId, r.ResourceTypeId })
            .Select(g => new SitemapResourceGroup(g.Key.CategoryId, g.Key.ResourceTypeId, g.Max(r => r.UpdatedAt)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<SitemapQuestionChapter>> GetQuestionChaptersAsync(CancellationToken cancellationToken = default) =>
        await db.Questions
            .AsNoTracking()
            .Where(q => q.Status == ContentStatus.Published)
            .GroupBy(q => q.CategoryId)
            .Select(g => new SitemapQuestionChapter(g.Key, g.Max(q => q.UpdatedAt)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}
