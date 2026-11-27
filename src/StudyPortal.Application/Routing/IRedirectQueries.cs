using StudyPortal.Domain.Seo;

namespace StudyPortal.Application.Routing;

public sealed record RedirectTarget(string? ToPath, RedirectKind Kind);

public interface IRedirectQueries
{
    /// <summary>
    /// Finds the redirect for the path or its longest stored prefix, so one row for a renamed
    /// category also redirects everything below it (the rest of the path is kept).
    /// </summary>
    /// <param name="normalizedPath">As produced by <see cref="Redirect.NormalizePath"/>, e.g. "/cbse/class-10".</param>
    Task<RedirectTarget?> FindAsync(string normalizedPath, CancellationToken cancellationToken = default);
}