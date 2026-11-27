using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Search;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Content;
using StudyPortal.Domain.Taxonomy;
using StudyPortal.Infrastructure.Content;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Search;

/// <summary>
/// Keeps the SearchIndex FTS5 table (created by the AddSearchIndex migration) in step with the content.
/// <para>
/// A row holds the searchable text plus the ids a URL is built from. Whether a result is public, and its URL,
/// are worked out from the taxonomy at query time, so publishing a category or changing a slug needs no re-index.
/// Only a rename has to touch other rows: names of ancestors are indexed as context ("Class 10 Science").
/// </para>
/// Statements run straight away on the context's connection. Editors call this after SaveChanges, inside their
/// own transaction, so a page and its search row are committed together.
/// </summary>
internal sealed class SearchIndexWriter(AppDbContext db) : ISearchIndexer
{
    /// <summary>Adds, refreshes or removes the row of one resource. Only published resources are indexed.</summary>
    public async Task IndexResourceAsync(int resourceId, CancellationToken cancellationToken)
    {
        await DeleteAsync(SearchKind.Resource, resourceId, cancellationToken).ConfigureAwait(false);

        var resource = await PublishedResources(r => r.Id == resourceId)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (resource is null)
        {
            return;
        }

        var names = await LoadCategoryNamesAsync(cancellationToken).ConfigureAwait(false);
        await InsertAsync(ToRow(resource, names), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Refreshes the row of one category. With <paramref name="withSubtree"/> (after a rename) also every
    /// category below it and their resources, whose context text contains the old name.
    /// </summary>
    public async Task IndexCategoryAsync(int categoryId, bool withSubtree, CancellationToken cancellationToken)
    {
        var path = await db.Categories
            .Where(c => c.Id == categoryId)
            .Select(c => c.Path)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (path is null)
        {
            return;
        }

        var subtreePrefix = path + "/";
        var categories = await CategorySources(c => c.Id == categoryId || (withSubtree && c.Path.StartsWith(subtreePrefix)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var names = await LoadCategoryNamesAsync(cancellationToken).ConfigureAwait(false);
        foreach (var category in categories)
        {
            await DeleteAsync(SearchKind.Category, category.Id, cancellationToken).ConfigureAwait(false);
            await InsertAsync(ToRow(category, names), cancellationToken).ConfigureAwait(false);
        }

        if (!withSubtree)
        {
            return;
        }

        var categoryIds = categories.Select(c => c.Id).ToList();

        // Every resource, whatever its status: one that was unpublished must not keep a stale row either.
        var resourceIds = await db.Resources
            .Where(r => categoryIds.Contains(r.CategoryId))
            .Select(r => r.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (var id in resourceIds)
        {
            await DeleteAsync(SearchKind.Resource, id, cancellationToken).ConfigureAwait(false);
        }

        await foreach (var resource in PublishedResources(r => categoryIds.Contains(r.CategoryId))
            .AsAsyncEnumerable()
            .WithCancellation(cancellationToken)
            .ConfigureAwait(false))
        {
            await InsertAsync(ToRow(resource, names), cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<int> RebuildAsync(CancellationToken cancellationToken = default)
    {
        var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (transaction.ConfigureAwait(false))
        {
            await db.Database.ExecuteSqlAsync($"DELETE FROM SearchIndex", cancellationToken).ConfigureAwait(false);

            var names = await LoadCategoryNamesAsync(cancellationToken).ConfigureAwait(false);
            var count = 0;

            var categories = await CategorySources(_ => true).ToListAsync(cancellationToken).ConfigureAwait(false);
            foreach (var category in categories)
            {
                await InsertAsync(ToRow(category, names), cancellationToken).ConfigureAwait(false);
                count++;
            }

            // Streamed: resource bodies can add up to more than we want in memory at once.
            await foreach (var resource in PublishedResources(_ => true)
                .AsAsyncEnumerable()
                .WithCancellation(cancellationToken)
                .ConfigureAwait(false))
            {
                await InsertAsync(ToRow(resource, names), cancellationToken).ConfigureAwait(false);
                count++;
            }

            // Merges the index segments written above into one, for faster queries.
            await db.Database.ExecuteSqlAsync($"INSERT INTO SearchIndex(SearchIndex) VALUES ('optimize')", cancellationToken)
                .ConfigureAwait(false);

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return count;
        }
    }

    /// <summary>
    /// The FTS rowid: entity id × 8 + kind. A row is then found by key (no scan), and ids of different kinds
    /// never collide.
    /// </summary>
    internal static long RowIdFor(SearchKind kind, int id) => ((long)id << 3) | (long)kind;

    // Filters go in before the projection: EF can't translate a Where on the projected records.
    private IQueryable<CategorySource> CategorySources(Expression<Func<Category, bool>> filter) =>
        db.Categories
            .AsNoTracking()
            .Where(filter)
            .Select(c => new CategorySource(c.Id, c.Path, c.Name, c.IntroHtml));

    private IQueryable<ResourceSource> PublishedResources(Expression<Func<Resource, bool>> filter) =>
        db.Resources
            .AsNoTracking()
            .Where(r => r.Status == ContentStatus.Published)
            .Where(filter)
            .Select(r => new ResourceSource(
                r.Id,
                r.CategoryId,
                r.Category.Path,
                r.ResourceTypeId,
                r.ResourceType.Name,
                r.Title,
                r.Slug.Value,
                r.Year,
                r.IntroHtml,
                r.BodyHtml));

    /// <summary>Path → name of every category; a few thousand short rows at most.</summary>
    private Task<Dictionary<string, string>> LoadCategoryNamesAsync(CancellationToken cancellationToken) =>
        db.Categories
            .AsNoTracking()
            .ToDictionaryAsync(c => c.Path, c => c.Name, StringComparer.Ordinal, cancellationToken);

    private Task<int> DeleteAsync(SearchKind kind, int id, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"DELETE FROM SearchIndex WHERE rowid = {RowIdFor(kind, id)}", cancellationToken);

    private Task<int> InsertAsync(SearchRow row, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO SearchIndex (rowid, Title, Context, Body, CategoryId, ResourceTypeId, Slug)
            VALUES ({row.RowId}, {row.Title}, {row.Context}, {row.Body}, {row.CategoryId}, {row.ResourceTypeId}, {row.Slug})
            """,
            cancellationToken);

    /// <summary>A category's context is the names above it: "CBSE Class 10 Science" for a chapter.</summary>
    private static SearchRow ToRow(CategorySource category, Dictionary<string, string> names)
    {
        var slash = category.Path.LastIndexOf('/');
        var context = slash < 0 ? string.Empty : string.Join(' ', NamesAlong(category.Path[..slash], names));

        return new SearchRow(
            RowIdFor(SearchKind.Category, category.Id),
            category.Name,
            context,
            HtmlText.ToPlainText(category.IntroHtml),
            category.Id,
            ResourceTypeId: null,
            Slug: null);
    }

    /// <summary>A resource's context is its category chain, its type and its year: "CBSE Class 10 Science Light NCERT Solutions 2026".</summary>
    private static SearchRow ToRow(ResourceSource resource, Dictionary<string, string> names)
    {
        var context = string.Join(' ', NamesAlong(resource.CategoryPath, names).Append(resource.TypeName));
        if (resource.Year is { } year)
        {
            context += " " + year;
        }

        var body = HtmlText.ToPlainText(resource.IntroHtml) + " " + HtmlText.ToPlainText(resource.BodyHtml);

        return new SearchRow(
            RowIdFor(SearchKind.Resource, resource.Id),
            resource.Title,
            context,
            body.Trim(),
            resource.CategoryId,
            resource.ResourceTypeId,
            resource.Slug);
    }

    /// <summary>"cbse/class-10/science" → the names of "cbse", "cbse/class-10" and "cbse/class-10/science".</summary>
    private static IEnumerable<string> NamesAlong(string path, Dictionary<string, string> names)
    {
        for (var end = path.IndexOf('/', StringComparison.Ordinal); ; end = path.IndexOf('/', end + 1))
        {
            if (names.TryGetValue(end < 0 ? path : path[..end], out var name))
            {
                yield return name;
            }

            if (end < 0)
            {
                yield break;
            }
        }
    }

    private sealed record CategorySource(int Id, string Path, string Name, string? IntroHtml);

    private sealed record ResourceSource(
        int Id,
        int CategoryId,
        string CategoryPath,
        int ResourceTypeId,
        string TypeName,
        string Title,
        string Slug,
        int? Year,
        string? IntroHtml,
        string? BodyHtml);

    private sealed record SearchRow(
        long RowId, string Title, string Context, string Body, int CategoryId, int? ResourceTypeId, string? Slug);
}
