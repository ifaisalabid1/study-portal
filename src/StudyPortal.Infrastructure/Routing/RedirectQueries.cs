using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Routing;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Routing;

internal sealed class RedirectQueries(AppDbContext db) : IRedirectQueries
{
    public Task<RedirectTarget?> FindAsync(string normalizedPath, CancellationToken cancellationToken = default) =>
        db.Redirects
            .AsNoTracking()
            .Where(r => r.FromPath == normalizedPath)
            .Select(r => new RedirectTarget(r.ToPath, r.Kind))
            .SingleOrDefaultAsync(cancellationToken);
}