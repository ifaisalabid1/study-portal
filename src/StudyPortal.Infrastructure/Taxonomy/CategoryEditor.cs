using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Seo;
using StudyPortal.Domain.Taxonomy;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Taxonomy;

internal sealed class CategoryEditor(AppDbContext db, ITaxonomyProvider taxonomy) : ICategoryEditor
{
    private const int SqliteConstraintUnique = 2067;

    public async Task<int> CreateAsync(NewCategory category, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(category);

        var slug = ToSlug(category.Slug, category.Name);
        await EnsureSlugAllowedAsync(category.Kind, slug, cancellationToken).ConfigureAwait(false);

        Category created;
        if (category.ParentId is { } parentId)
        {
            // AddChild checks sibling slugs against Children, so load them.
            var parent = await db.Categories
                .Include(c => c.Children)
                .SingleOrDefaultAsync(c => c.Id == parentId, cancellationToken)
                .ConfigureAwait(false) ?? throw NotFound(parentId);

            created = parent.AddChild(category.Kind, category.Name, slug, NextSortOrder(parent.Children));
        }
        else
        {
            var roots = await db.Categories
                .Where(c => c.ParentId == null)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            if (roots.Any(r => r.Slug == slug))
            {
                throw new DomainException($"The URL /{slug} is already used by another category.");
            }

            created = Category.CreateRoot(category.Kind, category.Name, slug, NextSortOrder(roots));
            db.Categories.Add(created);
        }

        await SaveAsync(cancellationToken).ConfigureAwait(false);
        return created.Id;
    }

    public async Task UpdateAsync(CategoryChanges changes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);

        // Parent is needed by ChangeSlug to rebuild the path.
        var category = await db.Categories
            .Include(c => c.Parent)
            .SingleOrDefaultAsync(c => c.Id == changes.Id, cancellationToken)
            .ConfigureAwait(false) ?? throw NotFound(changes.Id);

        category.Rename(changes.Name);
        category.UpdateContent(category.IntroHtml, changes.SeoTitle, changes.SeoDescription);

        var newSlug = ToSlug(changes.Slug, changes.Name);
        if (newSlug != category.Slug)
        {
            await ChangeSlugAsync(category, newSlug, cancellationToken).ConfigureAwait(false);
        }

        await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SetPublishedAsync(int id, bool published, CancellationToken cancellationToken = default)
    {
        var category = await FindAsync(id, cancellationToken).ConfigureAwait(false);

        if (published)
        {
            category.Publish();
        }
        else
        {
            category.Unpublish();
        }

        await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task MoveAsync(int id, MoveDirection direction, CancellationToken cancellationToken = default)
    {
        var category = await FindAsync(id, cancellationToken).ConfigureAwait(false);

        var loaded = await db.Categories
            .Where(c => c.ParentId == category.ParentId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Same order as TaxonomySnapshot, so "up" means up on screen.
        var siblings = loaded.OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToList();

        var index = siblings.IndexOf(category);
        var other = direction == MoveDirection.Up ? index - 1 : index + 1;
        if (other < 0 || other >= siblings.Count)
        {
            return;
        }

        (siblings[index], siblings[other]) = (siblings[other], siblings[index]);

        // Renumber 0..n-1: fixes ties left by the seed or by hand edits. Unchanged rows aren't saved.
        for (var i = 0; i < siblings.Count; i++)
        {
            siblings[i].SetSortOrder(i);
        }

        await SaveAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task ChangeSlugAsync(Category category, Slug newSlug, CancellationToken cancellationToken)
    {
        await EnsureSlugAllowedAsync(category.Kind, newSlug, cancellationToken).ConfigureAwait(false);

        var taken = await db.Categories
            .AnyAsync(c => c.ParentId == category.ParentId && c.Slug == newSlug && c.Id != category.Id, cancellationToken)
            .ConfigureAwait(false);
        if (taken)
        {
            throw new DomainException($"A sibling of '{category.Name}' already uses the slug '{newSlug}'.");
        }

        // Only URLs the public could have seen (and Google indexed) need a redirect.
        var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
        var wasPublic = tree.IsVisible(category.Id);

        // Load the whole subtree. EF links every row to its tracked parent,
        // so refreshing top-down (by depth) gives each descendant its new path.
        var oldPath = category.Path;
        var descendants = await db.Categories
            .Where(c => c.Path.StartsWith(oldPath + "/"))
            .OrderBy(c => c.Depth)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        category.ChangeSlug(newSlug);
        foreach (var descendant in descendants)
        {
            descendant.RefreshPath();
        }

        await UpdateRedirectsAsync(
                Redirect.NormalizePath(oldPath), Redirect.NormalizePath(category.Path), wasPublic, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// One redirect row per renamed category: RedirectQueries matches by prefix, so it also covers
    /// every chapter, listing and resource URL below it.
    /// </summary>
    private async Task UpdateRedirectsAsync(string oldUrl, string newUrl, bool addRedirect, CancellationToken cancellationToken)
    {
        // 1. The new URL is live again (e.g. A→B, then back to A): a redirect away from it is dead weight.
        var shadowed = await db.Redirects
            .Where(r => r.FromPath == newUrl)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        db.Redirects.RemoveRange(shadowed);

        // 2. Collapse chains: redirects into the old subtree now point straight into the new one.
        var pointingIn = await db.Redirects
            .Where(r => r.FromPath != newUrl && (r.ToPath == oldUrl || r.ToPath!.StartsWith(oldUrl + "/")))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var redirect in pointingIn)
        {
            var target = newUrl + redirect.ToPath![oldUrl.Length..];
            if (target == redirect.FromPath)
            {
                db.Redirects.Remove(redirect);
            }
            else
            {
                redirect.Retarget(target);
            }
        }

        // 3. Old URL → new URL.
        if (addRedirect)
        {
            var existing = await db.Redirects
                .SingleOrDefaultAsync(r => r.FromPath == oldUrl, cancellationToken)
                .ConfigureAwait(false);

            if (existing is null)
            {
                db.Redirects.Add(Redirect.To(oldUrl, newUrl));
            }
            else
            {
                existing.Retarget(newUrl);
            }
        }
    }

    /// <summary>
    /// /subject/{x} is tried as a chapter before a resource listing, so a chapter named like a
    /// resource type ("worksheets") would hide that listing.
    /// </summary>
    private async Task EnsureSlugAllowedAsync(CategoryKind kind, Slug slug, CancellationToken cancellationToken)
    {
        if (kind != CategoryKind.Chapter)
        {
            return;
        }

        var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
        if (tree.FindResourceType(slug.Value) is { } type)
        {
            throw new DomainException($"'{slug}' is the URL of the resource type '{type.Name}'. Choose another slug.");
        }
    }

    private async Task<Category> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Categories.SingleOrDefaultAsync(c => c.Id == id, cancellationToken).ConfigureAwait(false)
        ?? throw NotFound(id);

    /// <summary>Saves, then drops the cached snapshot so the next request sees the change.</summary>
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: SqliteConstraintUnique })
        {
            // Lost a race with another save: the pre-checks passed but the unique index didn't.
            throw new DomainException("Another category already uses this URL. Reload the page and try again.", ex);
        }

        taxonomy.Invalidate();
    }

    private static Slug ToSlug(string? slug, string name) => Slug.From(string.IsNullOrWhiteSpace(slug) ? name : slug);

    private static int NextSortOrder(IEnumerable<Category> siblings) =>
        siblings.Select(c => c.SortOrder).DefaultIfEmpty(-1).Max() + 1;

    private static DomainException NotFound(int id) => new($"Category {id} no longer exists.");
}