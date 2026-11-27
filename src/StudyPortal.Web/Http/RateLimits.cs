using System.Globalization;
using System.Threading.RateLimiting;

using Microsoft.AspNetCore.RateLimiting;

namespace StudyPortal.Web.Http;

/// <summary>
/// Named rate-limit policies, applied with [EnableRateLimiting] on the page models. Partitions are per client IP,
/// which <see cref="ProxyExtensions.UseCloudflareForwardedHeaders"/> restores from Cloudflare's CF-Connecting-IP header.
/// </summary>
public static class RateLimits
{
    /// <summary>Sign-in and 2FA form posts: 10 per 5 minutes per IP. Identity's lockout still guards each account.</summary>
    public const string SignIn = "sign-in";

    /// <summary>Site search (live results send a request as the visitor types): 60 per minute per IP.</summary>
    public const string Search = "search";

    public static IServiceCollection AddRateLimits(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            // An empty 429 is re-executed through /error/429 by UseStatusCodePagesWithReExecute.
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };

            // Only the posts are limited: showing the sign-in form costs nothing.
            options.AddPolicy(SignIn, context => HttpMethods.IsPost(context.Request.Method)
                ? RateLimitPartition.GetFixedWindowLimiter(ClientIp(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(5),
                })
                : RateLimitPartition.GetNoLimiter("not-a-post"));

            options.AddPolicy(Search, context =>
                RateLimitPartition.GetSlidingWindowLimiter(ClientIp(context), _ => new SlidingWindowRateLimiterOptions
                {
                    PermitLimit = 60,
                    Window = TimeSpan.FromMinutes(1),
                    SegmentsPerWindow = 6,
                }));
        });

    private static string ClientIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
