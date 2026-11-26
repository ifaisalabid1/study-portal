using StudyPortal.Domain.Seo;

namespace StudyPortal.Application.Routing;

public sealed record RedirectTarget(string? ToPath, RedirectKind Kind);

public interface IRedirectQueries
{
    /// <param name="normalizedPath">As produced by <see cref="Redirect.NormalizePath"/>, e.g. "/cbse/class-10".</param>
    Task<RedirectTarget?> FindAsync(string normalizedPath, CancellationToken cancellationToken = default);
}