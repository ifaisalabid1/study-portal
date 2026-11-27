using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Common;
using StudyPortal.Application.Content;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Content;
using StudyPortal.Domain.Taxonomy;
using StudyPortal.Infrastructure.Persistence;
using StudyPortal.Infrastructure.Routing;
using StudyPortal.Infrastructure.Search;

namespace StudyPortal.Infrastructure.Content;

internal sealed class ResourceEditor(
    AppDbContext db,
    ITaxonomyProvider taxonomy,
    IRichTextSanitizer sanitizer,
    RedirectWriter redirects,
    SearchIndexWriter search,
    TimeProvider clock) : IResourceEditor
{
    private const int SqliteConstraintUnique = 2067;

    public async Task<int> CreateAsync(NewResource resource, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(resource);

        var (category, type) = await LoadPlacementAsync(resource.CategoryId, resource.ResourceTypeId, cancellationToken)
            .ConfigureAwait(false);
        var slug = ToSlug(resource.Slug, resource.Title);
        await EnsureUrlFreeAsync(category.Id, type.Id, slug, exceptId: 0, cancellationToken).ConfigureAwait(false);

        var created = Resource.Create(category, type, resource.Title, slug);
        db.Resources.Add(created);

        // New resources are drafts, so there is nothing to index yet.
        await SaveAsync(cancellationToken).ConfigureAwait(false);
        return created.Id;
    }

    public async Task UpdateAsync(ResourceChanges changes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);

        var resource = await LoadAsync(changes.Id, cancellationToken).ConfigureAwait(false);
        var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
        var oldPath = PathOf(tree, resource.CategoryId, resource.ResourceTypeId, resource.Slug);
        var wasPublic = resource.IsPublished && tree.IsVisible(resource.CategoryId);

        resource.Retitle(changes.Title);
        resource.SetYear(changes.Year);
        resource.SetLanguage(changes.Language);
        resource.UpdateSeo(changes.SeoTitle, changes.SeoDescription);
        resource.UpdateContent(sanitizer.Sanitize(changes.IntroHtml), sanitizer.Sanitize(changes.BodyHtml));

        var slug = ToSlug(changes.Slug, changes.Title);
        var moved = changes.CategoryId != resource.CategoryId || changes.ResourceTypeId != resource.ResourceTypeId;

        if (moved || slug != resource.Slug)
        {
            await EnsureUrlFreeAsync(changes.CategoryId, changes.ResourceTypeId, slug, resource.Id, cancellationToken)
                .ConfigureAwait(false);

            if (moved)
            {
                var (category, type) = await LoadPlacementAsync(changes.CategoryId, changes.ResourceTypeId, cancellationToken)
                    .ConfigureAwait(false);
                resource.MoveTo(category, type);
            }

            resource.ChangeSlug(slug);

            var newPath = PathOf(tree, changes.CategoryId, changes.ResourceTypeId, slug);
            await redirects.MoveAsync(oldPath, newPath, wasPublic, cancellationToken).ConfigureAwait(false);
        }

        await SaveAndIndexAsync(resource.Id, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetStatusAsync(int id, ContentStatus status, CancellationToken cancellationToken = default)
    {
        var resource = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
        var path = PathOf(tree, resource.CategoryId, resource.ResourceTypeId, resource.Slug);
        var wasPublic = resource.IsPublished && tree.IsVisible(resource.CategoryId);

        switch (status)
        {
            case ContentStatus.Published:
                resource.Publish(clock.GetUtcNow().UtcDateTime);
                // A 410 left by an earlier archive would answer again once the page is unpublished.
                await redirects.ClearAsync(path, cancellationToken).ConfigureAwait(false);
                break;

            case ContentStatus.Draft:
                resource.Unpublish();
                break;

            case ContentStatus.Archived:
                resource.Archive();
                if (wasPublic)
                {
                    await redirects.GoneAsync(path, cancellationToken).ConfigureAwait(false);
                }

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, null);
        }

        await SaveAndIndexAsync(resource.Id, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Files are loaded too: the publish rules count them.</summary>
    private async Task<Resource> LoadAsync(int id, CancellationToken cancellationToken) =>
        await db.Resources
            .Include(r => r.Files)
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken)
            .ConfigureAwait(false)
        ?? throw new DomainException($"Resource {id} no longer exists.");

    private async Task<(Category Category, ResourceType Type)> LoadPlacementAsync(
        int categoryId, int resourceTypeId, CancellationToken cancellationToken)
    {
        var category = await db.Categories.FindAsync([categoryId], cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException($"Category {categoryId} no longer exists.");
        var type = await db.ResourceTypes.FindAsync([resourceTypeId], cancellationToken).ConfigureAwait(false)
            ?? throw new DomainException($"Resource type {resourceTypeId} no longer exists.");
        return (category, type);
    }

    private async Task EnsureUrlFreeAsync(
        int categoryId, int resourceTypeId, Slug slug, int exceptId, CancellationToken cancellationToken)
    {
        var taken = await db.Resources
            .AnyAsync(
                r => r.CategoryId == categoryId && r.ResourceTypeId == resourceTypeId && r.Slug == slug && r.Id != exceptId,
                cancellationToken)
            .ConfigureAwait(false);

        if (taken)
        {
            throw new DomainException($"Another resource of this type in this category already uses the slug '{slug}'.");
        }
    }

    /// <summary>Saves and refreshes the search row in one transaction, so search never disagrees with the page.</summary>
    private async Task SaveAndIndexAsync(int resourceId, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await SaveAsync(cancellationToken).ConfigureAwait(false);
            await search.IndexResourceAsync(resourceId, cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: SqliteConstraintUnique })
        {
            throw new DomainException("Another resource already uses this URL. Reload the page and try again.", ex);
        }
    }

    /// <summary>"cbse/class-10/science/worksheets/worksheet-1", from the in-memory taxonomy.</summary>
    private static string PathOf(TaxonomySnapshot tree, int categoryId, int resourceTypeId, Slug slug)
    {
        var category = tree.FindById(categoryId)
            ?? throw new DomainException($"Category {categoryId} no longer exists.");
        var type = tree.FindResourceType(resourceTypeId)
            ?? throw new DomainException($"Resource type {resourceTypeId} no longer exists.");
        return $"{category.Path}/{type.Slug}/{slug.Value}";
    }

    private static Slug ToSlug(string? slug, string title) => Slug.From(string.IsNullOrWhiteSpace(slug) ? title : slug);
}
