using Microsoft.AspNetCore.StaticAssets;

namespace StudyPortal.Web.Http;

public static class StaticAssetCaching
{
    private const string ViteChunkRoutePrefix = "dist/chunks/";

    /// <summary>
    /// Vite names shared chunks after their content (vite.config.js: chunks/[name]-[hash].js), but other modules import
    /// them by that name rather than through a fingerprinted URL, so MapStaticAssets serves them as "no-cache" and the
    /// browser revalidates them on every page view. The name changes whenever the content does, so cache them for good,
    /// like the fingerprinted URLs.
    /// </summary>
    public static StaticAssetsEndpointConventionBuilder WithImmutableViteChunks(this StaticAssetsEndpointConventionBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // Finally: runs after MapStaticAssets has built each endpoint's request delegate.
        builder.Finally(endpoint =>
        {
            if (endpoint is RouteEndpointBuilder { RoutePattern.RawText: { } route, RequestDelegate: { } serve }
                && route.TrimStart('/').StartsWith(ViteChunkRoutePrefix, StringComparison.Ordinal))
            {
                endpoint.RequestDelegate = context =>
                {
                    context.Response.OnStarting(() =>
                    {
                        if (context.Response.StatusCode is StatusCodes.Status200OK or StatusCodes.Status304NotModified)
                        {
                            context.Response.Headers.CacheControl = "max-age=31536000, immutable";
                        }

                        return Task.CompletedTask;
                    });
                    return serve(context);
                };
            }
        });

        return builder;
    }
}