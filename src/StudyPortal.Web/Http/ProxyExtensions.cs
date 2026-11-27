using Microsoft.AspNetCore.HttpOverrides;

namespace StudyPortal.Web.Http;

public static class ProxyExtensions
{
    /// <summary>
    /// In production the app listens on localhost only, behind cloudflared (a Cloudflare Tunnel) on the same machine.
    /// Forwarded headers are trusted only from loopback, the middleware's default, so nobody can spoof them from outside.
    /// <list type="bullet">
    /// <item>The client IP comes from CF-Connecting-IP: Cloudflare always sets it to the visitor's address,
    /// unlike X-Forwarded-For, whose left part the visitor controls.</item>
    /// <item>X-Forwarded-Proto makes Request.Scheme "https", so canonical links, secure cookies and HSTS work.</item>
    /// </list>
    /// </summary>
    public static IServiceCollection AddCloudflareForwardedHeaders(this IServiceCollection services) =>
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardedForHeaderName = "CF-Connecting-IP";
        });

    /// <summary>Call first, so every later middleware sees the visitor's IP and scheme.</summary>
    public static IApplicationBuilder UseCloudflareForwardedHeaders(this IApplicationBuilder app) =>
        app.UseForwardedHeaders();
}
