using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

using StudyPortal.Application.Common;
using StudyPortal.Application.Content;
using StudyPortal.Application.Routing;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Taxonomy;
using StudyPortal.Web.Pages.Browse;

namespace StudyPortal.Web.Pages;

/// <summary>Every public content URL lands here; <see cref="PageResolver"/> decides what it is.</summary>
public sealed class BrowseModel(PageResolver resolver, ITaxonomyProvider taxonomy, IContentQueries content) : PageModel
{
    public const int PageSize = 20;

    public string Title { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public IReadOnlyList<Crumb> Breadcrumbs { get; private set; } = [];

    /// <summary>The last breadcrumb's URL (+ ?page=n), rendered as &lt;link rel="canonical"&gt;.</summary>
    public string CanonicalPath { get; private set; } = "/";

    public CategoryHubView? Hub { get; private set; }
    public ResourceListingView? Listing { get; private set; }
    public ResourceDetailView? Detail { get; private set; }

    // "page" is a reserved route value in Razor Pages, so bind the query string explicitly.
    public async Task<IActionResult> OnGetAsync(
        string? path, [FromQuery(Name = "page")] int pageNumber = 1, CancellationToken cancellationToken = default)
    {
        if (pageNumber < 1)
        {
            return NotFound();
        }

        var resolution = await resolver.ResolveAsync(path ?? string.Empty, cancellationToken);
        var tree = await taxonomy.GetAsync(cancellationToken);

        switch (resolution)
        {
            case PageResolution.CategoryPage p when pageNumber == 1:
                await LoadHubAsync(tree, p.Category, cancellationToken);
                return Page();

            case PageResolution.ResourceListingPage p:
                return await LoadListingAsync(tree, p.Category, p.ResourceType, pageNumber, cancellationToken)
                    ? Page()
                    : NotFound();

            case PageResolution.ResourcePage p when pageNumber == 1:
                LoadDetail(tree, p.Category, p.ResourceType, p.Resource);
                return Page();

            case PageResolution.Redirect r:
                return r.Permanent ? RedirectPermanent(r.Location) : Redirect(r.Location);

            case PageResolution.Gone:
                return StatusCode(StatusCodes.Status410Gone);

            default:
                return NotFound();
        }
    }

    private async Task LoadHubAsync(TaxonomySnapshot tree, CategoryNode category, CancellationToken cancellationToken)
    {
        var ids = tree.GetSelfAndDescendantIds(category.Id);
        var data = await content.GetCategoryContentAsync(category.Id, ids, cancellationToken);

        // Listing URLs only exist below subjects and chapters (see PageResolver).
        var types = category.Kind is CategoryKind.Subject or CategoryKind.Chapter
            ? tree.ResourceTypes
                .Where(t => data.ResourceCountsByType.ContainsKey(t.Id))
                .Select(t => new TypeLink(t, $"{category.Url}/{t.Slug}", data.ResourceCountsByType[t.Id]))
                .ToList()
            : [];

        Hub = new CategoryHubView(category, data.IntroHtml, tree.GetVisibleChildren(category.Id), types);
        Breadcrumbs = BuildCrumbs(tree, category);
        CanonicalPath = category.Url;
        Title = category.SeoTitle ?? FullName(Breadcrumbs);
        Description = category.SeoDescription
            ?? $"Free {FullName(Breadcrumbs)} study material: notes, worksheets, sample papers and more.";
    }

    private async Task<bool> LoadListingAsync(
        TaxonomySnapshot tree, CategoryNode category, ResourceTypeNode type, int pageNumber, CancellationToken cancellationToken)
    {
        var ids = tree.GetSelfAndDescendantIds(category.Id);
        var page = await content.ListResourcesAsync(ids, type.Id, pageNumber, PageSize, cancellationToken);

        // An empty listing is a thin page: keep it out of search results until it has content.
        if (page.TotalCount == 0 || pageNumber > page.TotalPages)
        {
            return false;
        }

        var listingUrl = $"{category.Url}/{type.Slug}";
        var links = page.Items
            .Select(r => new ResourceLink(r, ResourceUrl(tree, r.CategoryId, type, r.Slug)))
            .ToList();

        Listing = new ResourceListingView(
            category, type, listingUrl, new PagedResult<ResourceLink>(links, page.Page, page.PageSize, page.TotalCount));

        Breadcrumbs = [.. BuildCrumbs(tree, category), new Crumb(type.Name, listingUrl)];
        CanonicalPath = pageNumber == 1 ? listingUrl : $"{listingUrl}?page={pageNumber}";
        var name = FullName(Breadcrumbs);
        Title = pageNumber == 1 ? name : $"{name} (page {pageNumber})";
        Description = $"Download free {name} as PDF. Updated regularly.";
        return true;
    }

    private void LoadDetail(TaxonomySnapshot tree, CategoryNode category, ResourceTypeNode type, ResourceDetails resource)
    {
        var listingUrl = $"{category.Url}/{type.Slug}";
        Detail = new ResourceDetailView(category, type, listingUrl, resource);

        Breadcrumbs =
        [
            .. BuildCrumbs(tree, category),
            new Crumb(type.Name, listingUrl),
            new Crumb(resource.Title, ResourceUrl(tree, category.Id, type, resource.Slug)),
        ];
        CanonicalPath = Breadcrumbs[^1].Url;
        Title = resource.SeoTitle ?? resource.Title;
        Description = resource.SeoDescription ?? $"{resource.Title}: free {FullName(Breadcrumbs.Take(Breadcrumbs.Count - 1))} for download.";
    }

    private static List<Crumb> BuildCrumbs(TaxonomySnapshot tree, CategoryNode category) =>
        [.. tree.GetAncestorsAndSelf(category.Id).Select(c => new Crumb(c.Name, c.Url))];

    private static string FullName(IEnumerable<Crumb> crumbs) => string.Join(' ', crumbs.Select(c => c.Name));

    // A listing on a subject also shows its chapters' resources, so build each URL from the resource's own category.
    private static string ResourceUrl(TaxonomySnapshot tree, int categoryId, ResourceTypeNode type, string slug) =>
        $"{tree.FindById(categoryId)?.Url}/{type.Slug}/{slug}";
}