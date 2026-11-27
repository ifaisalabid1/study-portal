using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Common;
using StudyPortal.Application.Routing;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Taxonomy;
using StudyPortal.Infrastructure.Persistence;
using StudyPortal.Infrastructure.Routing;
using StudyPortal.Infrastructure.Search;

namespace StudyPortal.Infrastructure.Taxonomy;

internal sealed class CategoryEditor(
    AppDbContext db,
    ITaxonomyProvider taxonomy,
    IRichTextSanitizer sanitizer,
    RedirectWriter redirects,
    SearchIndexWriter search) : ICategoryEditor
{
    private const int SqliteConstraintUnique = 2067;

    public Task<string?> GetIntroHtmlAsync(int id, CancellationToken cancellationToken = default) =>
        db.Categories
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => c.IntroHtml)
            .SingleOrDefaultAsync(cancellationToken);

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

        await SaveAsync(cancellationToken, reindex: created).ConfigureAwait(false);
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

        var oldName = category.Name;
        category.Rename(changes.Name);
        category.UpdateContent(sanitizer.Sanitize(changes.IntroHtml), changes.SeoTitle, changes.SeoDescription);

        var newSlug = ToSlug(changes.Slug, changes.Name);
        if (newSlug != category.Slug)
        {
            await ChangeSlugAsync(category, newSlug, cancellationToken).ConfigureAwait(false);
        }

        // A new name is part of every row below (as context); a slug change needs nothing (URLs are built at query time).
        await SaveAsync(cancellationToken, reindex: category, withSubtree: category.Name != oldName).ConfigureAwait(false);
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

        await redirects.MoveAsync(oldPath, category.Path, wasPublic, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Root categories can't take a URL the app uses itself (/search, /admin …). And /subject/{x} is tried as a
    /// chapter before a resource listing, so a chapter named like a resource type ("worksheets") would hide that listing.
    /// </summary>
    private async Task EnsureSlugAllowedAsync(CategoryKind kind, Slug slug, CancellationToken cancellationToken)
    {
        if (kind is CategoryKind.Board or CategoryKind.Exam && PageResolver.ReservedRootSlugs.Contains(slug.Value))
        {
            throw new DomainException($"/{slug} is used by the site itself. Choose another slug.");
        }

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

    /// <summary>
    /// Saves and, for <paramref name="reindex"/>, refreshes its search rows in the same transaction.
    /// The cached snapshot is dropped only after the commit, so a request in between can't cache the old tree again.
    /// </summary>
    private async Task SaveAsync(CancellationToken cancellationToken, Category? reindex = null, bool withSubtree = false)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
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

            if (reindex is not null)
            {
                await search.IndexCategoryAsync(reindex.Id, withSubtree, cancellationToken).ConfigureAwait(false);
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        taxonomy.Invalidate();
    }

    private static Slug ToSlug(string? slug, string name) => Slug.From(string.IsNullOrWhiteSpace(slug) ? name : slug);

    private static int NextSortOrder(IEnumerable<Category> siblings) =>
        siblings.Select(c => c.SortOrder).DefaultIfEmpty(-1).Max() + 1;

    private static DomainException NotFound(int id) => new($"Category {id} no longer exists.");
}