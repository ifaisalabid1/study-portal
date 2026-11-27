using System.Diagnostics.CodeAnalysis;

using StudyPortal.Application.Content;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Seo;
using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Application.Routing;

/// <summary>
/// Turns a catch-all URL path into the page it represents.
/// Order: category → chapter MCQs → resource listing → resource → stored redirect → 404.
/// Costs zero queries for hub pages (taxonomy is in memory) and one query for a resource page.
/// </summary>
public sealed class PageResolver(ITaxonomyProvider taxonomy, IContentQueries content, IRedirectQueries redirects)
{
    /// <summary>The last URL segment of a chapter's MCQ page. Reserved: never use it as a resource-type slug.</summary>
    public const string McqSegment = "mcq";
    /// <summary>
    /// Top-level URLs taken by the app itself (/admin, /error, /files, /search). A literal route beats the catch-all,
    /// so a board or exam with one of these slugs would never be reachable.
    /// </summary>
    public static readonly IReadOnlySet<string> ReservedRootSlugs =
        new HashSet<string>(["admin", "error", "files", "search"], StringComparer.Ordinal);

    private const int MaxSegments = 8;

    /// <param name="path">The canonical path without leading slash, e.g. "cbse/class-10/science".</param>
    public async Task<PageResolution> ResolveAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(path);

        var segments = path.Split('/');
        if (segments.Length > MaxSegments || !segments.All(s => Slug.TryParse(s, out _)))
        {
            return new PageResolution.NotFound();
        }

        var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);

        // 1. A hub or chapter page.
        var category = tree.FindByPath(path);
        if (category is not null && tree.IsVisible(category.Id))
        {
            return new PageResolution.CategoryPage(category);
        }

        // 2. /{chapter}/mcq: the chapter's practice questions. Chapters have no child categories, and no resource
        //    type may use the slug "mcq", so this can't shadow anything.
        if (segments.Length >= 2 && segments[^1] == McqSegment
            && tree.FindByPath(string.Join('/', segments[..^1])) is { Kind: CategoryKind.Chapter } chapter
            && tree.IsVisible(chapter.Id))
        {
            return new PageResolution.McqPage(chapter);
        }

        // 3. /{category}/{type}: a listing of one resource type.
        if (segments.Length >= 2 && TryGetResourceParent(tree, segments[..^1], out var listingParent)
            && tree.FindResourceType(segments[^1]) is { } listingType)
        {
            return new PageResolution.ResourceListingPage(listingParent, listingType);
        }

        // 4. /{category}/{type}/{slug}: a single resource.
        if (segments.Length >= 3 && TryGetResourceParent(tree, segments[..^2], out var resourceParent)
            && tree.FindResourceType(segments[^2]) is { } resourceType)
        {
            var resource = await content
                .GetResourceAsync(resourceParent.Id, resourceType.Id, segments[^1], cancellationToken)
                .ConfigureAwait(false);

            if (resource is not null)
            {
                return new PageResolution.ResourcePage(resourceParent, resourceType, resource);
            }
        }

        // 5. A URL that used to exist.
        var redirect = await redirects
            .FindAsync(Redirect.NormalizePath(path), cancellationToken)
            .ConfigureAwait(false);

        return redirect switch
        {
            { Kind: RedirectKind.Gone } => new PageResolution.Gone(),
            { ToPath: { } to } => new PageResolution.Redirect(to, redirect.Kind == RedirectKind.Permanent),
            _ => new PageResolution.NotFound(),
        };
    }

    /// <summary>Resources hang only on visible subjects and chapters.</summary>
    private static bool TryGetResourceParent(
        TaxonomySnapshot tree, string[] segments, [NotNullWhen(true)] out CategoryNode? node)
    {
        var found = tree.FindByPath(string.Join('/', segments));
        if (found is { Kind: CategoryKind.Subject or CategoryKind.Chapter } && tree.IsVisible(found.Id))
        {
            node = found;
            return true;
        }

        node = null;
        return false;
    }
}
