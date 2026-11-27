namespace StudyPortal.Application.Seo;

/// <summary>The published content the sitemaps list. Visibility (hidden categories) is applied by <see cref="SitemapService"/>.</summary>
public interface ISitemapQueries
{
    Task<int> CountPublishedResourcesAsync(CancellationToken cancellationToken = default);

    /// <summary>Published resources ordered by id, so each sitemap file always holds the same ones.</summary>
    Task<IReadOnlyList<SitemapResource>> ListPublishedResourcesAsync(
        int skip, int take, CancellationToken cancellationToken = default);

    /// <summary>One row per category and resource type that has published resources, with the latest change.</summary>
    Task<IReadOnlyList<SitemapResourceGroup>> GetResourceGroupsAsync(CancellationToken cancellationToken = default);

    /// <summary>One row per chapter that has published questions, with the latest change.</summary>
    Task<IReadOnlyList<SitemapQuestionChapter>> GetQuestionChaptersAsync(CancellationToken cancellationToken = default);
}

public sealed record SitemapResource(int CategoryId, int ResourceTypeId, string Slug, DateTime UpdatedAt);

public sealed record SitemapResourceGroup(int CategoryId, int ResourceTypeId, DateTime LastModified);

public sealed record SitemapQuestionChapter(int CategoryId, DateTime LastModified);