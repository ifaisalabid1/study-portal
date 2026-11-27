using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Routing;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Routing;

internal sealed class RedirectQueries(AppDbContext db) : IRedirectQueries
{
    public async Task<RedirectTarget?> FindAsync(string normalizedPath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(normalizedPath);

        // "/a/b/c" → ["/a/b/c", "/a/b", "/a"]. A redirect for a renamed category also covers
        // every URL below it; the longest (most specific) match wins.
        var prefixes = new List<string>();
        for (var path = normalizedPath; path.Length > 1; path = path[..path.LastIndexOf('/')])
        {
            prefixes.Add(path);
        }

        var match = await db.Redirects
            .AsNoTracking()
            .Where(r => prefixes.Contains(r.FromPath))
            .OrderByDescending(r => r.FromPath.Length)
            .Select(r => new { r.FromPath, r.ToPath, r.Kind })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (match is null)
        {
            return null;
        }

        // Keep the rest of the URL: /old/chapter-1/notes → /new/chapter-1/notes.
        var toPath = match.ToPath is null ? null : match.ToPath + normalizedPath[match.FromPath.Length..];
        return new RedirectTarget(toPath, match.Kind);
    }
}