using Microsoft.AspNetCore.Http.Extensions;

namespace StudyPortal.Web.Http;

/// <summary>
/// One URL per page: lowercase, no trailing slash, no empty segments.
/// Anything else gets a single 301 to the canonical form (query string kept), so search engines never see duplicates.
/// </summary>
public sealed class CanonicalUrlMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var request = context.Request;
        var path = request.Path.Value;

        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method)
            || string.IsNullOrEmpty(path) || path == "/"
            || path.Contains('\\', StringComparison.Ordinal) // "/\evil.com" would become an open redirect
            || LooksLikeFile(path))
        {
            return next(context);
        }

        var canonical = ToCanonical(path);
        if (string.Equals(canonical, path, StringComparison.Ordinal))
        {
            return next(context);
        }

        context.Response.StatusCode = StatusCodes.Status301MovedPermanently;
        context.Response.Headers.Location = UriHelper.BuildRelative(request.PathBase, new PathString(canonical), request.QueryString);
        return Task.CompletedTask;
    }

    private static string ToCanonical(string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length == 0 ? "/" : "/" + string.Join('/', segments).ToLowerInvariant();
    }

    // Static assets (/dist/site.abc123.css) are served as they are.
    private static bool LooksLikeFile(string path) =>
        path.AsSpan(path.LastIndexOf('/') + 1).Contains('.');
}

public static class CanonicalUrlMiddlewareExtensions
{
    public static IApplicationBuilder UseCanonicalUrls(this IApplicationBuilder app) =>
        app.UseMiddleware<CanonicalUrlMiddleware>();
}
