namespace StudyPortal.Web.Http;

/// <summary>
/// Browser security headers on every response. The Content-Security-Policy allows scripts and styles from
/// this site only: the pages use no inline scripts, no inline event handlers and no eval
/// (htmx without hx-on, the CSP build of Alpine). Images may also come from any https URL
/// (R2 files and images pasted into the rich-text editor).
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment environment)
{
    private readonly string contentSecurityPolicy = string.Join("; ",
    [
        "default-src 'self'",
        "script-src 'self'",
        "style-src 'self'",
        "img-src 'self' https: data:",
        "font-src 'self'",
        "connect-src 'self'",
        "object-src 'none'",
        "base-uri 'self'",
        "form-action 'self'",
        "frame-ancestors 'none'",
        // Development runs on plain http://127.0.0.1, where upgrading would break every request.
        .. environment.IsDevelopment() ? Array.Empty<string>() : ["upgrade-insecure-requests"],
    ]);

    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = contentSecurityPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY"; // frame-ancestors for browsers that predate CSP 2
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";

        return next(context);
    }
}

public static class SecurityHeadersMiddlewareExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.UseMiddleware<SecurityHeadersMiddleware>();
}
