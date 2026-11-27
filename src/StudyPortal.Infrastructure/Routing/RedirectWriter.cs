using Microsoft.EntityFrameworkCore;

using StudyPortal.Domain.Seo;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Routing;

/// <summary>
/// Keeps the Redirects table right when a public URL moves or is removed. Paths are normalised here.
/// Doesn't save: the caller's SaveChanges commits it together with the content change.
/// </summary>
internal sealed class RedirectWriter(AppDbContext db)
{
    /// <summary>
    /// A page (and, by prefix, everything below it) moved from <paramref name="oldPath"/> to <paramref name="newPath"/>.
    /// </summary>
    /// <param name="addRedirect">False when the old URL was never public: chains are still collapsed, but no new row is added.</param>
    public async Task MoveAsync(string oldPath, string newPath, bool addRedirect, CancellationToken cancellationToken)
    {
        var oldUrl = Redirect.NormalizePath(oldPath);
        var newUrl = Redirect.NormalizePath(newPath);

        // 1. The new URL is live again (e.g. A→B, then back to A): a redirect away from it is dead weight.
        await ClearAsync(newUrl, cancellationToken).ConfigureAwait(false);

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

        // 3. Old URL → new URL. One row covers every page below it (RedirectQueries matches by prefix).
        if (addRedirect)
        {
            var existing = await FindAsync(oldUrl, cancellationToken).ConfigureAwait(false);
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

    /// <summary>The page at <paramref name="path"/> was removed on purpose: answer 410 so Google drops it.</summary>
    public async Task GoneAsync(string path, CancellationToken cancellationToken)
    {
        var url = Redirect.NormalizePath(path);
        var existing = await FindAsync(url, cancellationToken).ConfigureAwait(false);
        if (existing is null)
        {
            db.Redirects.Add(Redirect.Gone(url));
        }
        else
        {
            existing.MarkGone();
        }
    }

    /// <summary>Content is live at <paramref name="path"/> again: drop any redirect or 410 stored for it.</summary>
    public async Task ClearAsync(string path, CancellationToken cancellationToken)
    {
        var url = Redirect.NormalizePath(path);
        var stale = await db.Redirects
            .Where(r => r.FromPath == url)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        db.Redirects.RemoveRange(stale);
    }

    private Task<Redirect?> FindAsync(string url, CancellationToken cancellationToken) =>
        db.Redirects.SingleOrDefaultAsync(r => r.FromPath == url, cancellationToken);
}
