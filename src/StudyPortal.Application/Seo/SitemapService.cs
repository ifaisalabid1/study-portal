using StudyPortal.Application.Routing;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Application.Seo;

/// <summary>One &lt;url&gt; entry: a site-relative path and when its content last changed (UTC).</summary>
public sealed record SitemapUrl(string Path, DateTime? LastModified);

/// <summary>
/// The URLs search engines should crawl, chosen by the same rules as <see cref="PageResolver"/>, so every URL
/// answers 200: visible categories, non-empty listings, chapters with questions and published resources.
/// </summary>
public sealed class SitemapService(ITaxonomyProvider taxonomy, ISitemapQueries queries)
{
    /// <summary>Resources per sitemap file. The protocol allows 50,000 URLs and 50 MB per file.</summary>
    public const int ResourcesPerFile = 10_000;

    /// <remarks>
    /// The count includes resources in hidden categories, which <see cref="GetResourcesAsync"/> leaves out,
    /// so a file can hold fewer URLs than the limit (even none). That's still a valid sitemap.
    /// </remarks>
    public async Task<int> CountResourceFilesAsync(CancellationToken cancellationToken = default)
    {
        var count = await queries.CountPublishedResourcesAsync(cancellationToken).ConfigureAwait(false);
        return (count + ResourcesPerFile - 1) / ResourcesPerFile;
    }

    /// <summary>The home page, then every visible category in tree order with its listings and MCQ page.</summary>
    public async Task<IReadOnlyList<SitemapUrl>> GetPagesAsync(CancellationToken cancellationToken = default)
    {
        var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
        var groups = await queries.GetResourceGroupsAsync(cancellationToken).ConfigureAwait(false);
        var chapters = await queries.GetQuestionChaptersAsync(cancellationToken).ConfigureAwait(false);

        // A resource appears on its own category's pages and on every hub and listing above it.
        var hubs = new Dictionary<int, DateTime>();
        var listings = new Dictionary<(int CategoryId, int TypeId), DateTime>();
        foreach (var group in groups.Where(g => tree.IsVisible(g.CategoryId)))
        {
            foreach (var node in tree.GetAncestorsAndSelf(group.CategoryId))
            {
                Bump(hubs, node.Id, group.LastModified);
                if (node.Kind is CategoryKind.Subject or CategoryKind.Chapter)
                {
                    Bump(listings, (node.Id, group.ResourceTypeId), group.LastModified);
                }
            }
        }

        var mcqs = chapters
            .Where(c => tree.FindById(c.CategoryId) is { Kind: CategoryKind.Chapter } && tree.IsVisible(c.CategoryId))
            .ToDictionary(c => c.CategoryId, c => c.LastModified);
        foreach (var (chapterId, lastModified) in mcqs)
        {
            Bump(hubs, chapterId, lastModified); // the chapter hub shows the question count
        }

        var urls = new List<SitemapUrl> { new("/", null) };
        foreach (var root in tree.Roots.Where(r => tree.IsVisible(r.Id)))
        {
            AddCategory(tree, root, hubs, listings, mcqs, urls);
        }

        return urls;
    }

    /// <param name="file">1-based; see <see cref="CountResourceFilesAsync"/>.</param>
    public async Task<IReadOnlyList<SitemapUrl>> GetResourcesAsync(int file, CancellationToken cancellationToken = default)
    {
        if (file < 1)
        {
            return [];
        }

        var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
        var resources = await queries
            .ListPublishedResourcesAsync((file - 1) * ResourcesPerFile, ResourcesPerFile, cancellationToken)
            .ConfigureAwait(false);

        var urls = new List<SitemapUrl>(resources.Count);
        foreach (var resource in resources)
        {
            // Resources hang only on visible subjects and chapters (see PageResolver).
            if (tree.FindById(resource.CategoryId) is { Kind: CategoryKind.Subject or CategoryKind.Chapter } category
                && tree.IsVisible(category.Id)
                && tree.FindResourceType(resource.ResourceTypeId) is { } type)
            {
                urls.Add(new SitemapUrl($"{category.Url}/{type.Slug}/{resource.Slug}", resource.UpdatedAt));
            }
        }

        return urls;
    }

    private static void AddCategory(
        TaxonomySnapshot tree,
        CategoryNode category,
        Dictionary<int, DateTime> hubs,
        Dictionary<(int CategoryId, int TypeId), DateTime> listings,
        Dictionary<int, DateTime> mcqs,
        List<SitemapUrl> urls)
    {
        var hubChanged = hubs.TryGetValue(category.Id, out var contentChanged) && contentChanged > category.UpdatedAt
            ? contentChanged
            : category.UpdatedAt;
        urls.Add(new SitemapUrl(category.Url, hubChanged));

        foreach (var type in tree.ResourceTypes)
        {
            if (listings.TryGetValue((category.Id, type.Id), out var listingChanged))
            {
                urls.Add(new SitemapUrl($"{category.Url}/{type.Slug}", listingChanged));
            }
        }

        if (mcqs.TryGetValue(category.Id, out var mcqChanged))
        {
            urls.Add(new SitemapUrl($"{category.Url}/{PageResolver.McqSegment}", mcqChanged));
        }

        foreach (var child in tree.GetVisibleChildren(category.Id))
        {
            AddCategory(tree, child, hubs, listings, mcqs, urls);
        }
    }

    private static void Bump<TKey>(Dictionary<TKey, DateTime> latest, TKey key, DateTime value)
        where TKey : notnull
    {
        if (!latest.TryGetValue(key, out var current) || value > current)
        {
            latest[key] = value;
        }
    }
}
