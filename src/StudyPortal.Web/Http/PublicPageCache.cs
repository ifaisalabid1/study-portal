using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.OutputCaching;

namespace StudyPortal.Web.Http;

/// <summary>
/// Server-side output cache for the public pages. The defaults already skip anything personal: only 200s to
/// anonymous GET/HEAD requests are stored, never a response that sets a cookie (and the admin cookies are
/// scoped to /admin, so public requests never carry one).
/// </summary>
public static class PublicPageCache
{
    /// <summary>Apply with [OutputCache(PolicyName = …)] on a page or .CacheOutput(…) on an endpoint.</summary>
    public const string PolicyName = "public-page";

    /// <summary>Every cached public response carries this tag, so one eviction clears them all.</summary>
    public const string Tag = "public";

    public static IServiceCollection AddPublicPageCache(this IServiceCollection services) =>
        services.AddOutputCache(options => options.AddPolicy(PolicyName, policy => policy
            // MCQ answer checks (?q=…&a=…) are one-off pages: don't fill the cache with them.
            .With(context => !context.HttpContext.Request.Query.ContainsKey("q"))
            // Only ?page changes the content; other parameters (utm_source, fbclid…) share one entry.
            .SetVaryByQuery("page")
            .Expire(TimeSpan.FromHours(1))
            .Tag(Tag)));
}

/// <summary>
/// Added to every admin page: after a form post (create, edit, publish, upload, delete…) it evicts all cached public
/// pages. Edits are rare, and a change shows up on many pages (menus, breadcrumbs, counts, listings), so clearing
/// everything is simpler and safer than working out which pages are affected.
/// </summary>
public sealed class EvictPublicPagesFilter : IAsyncPageFilter
{
    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;

    public async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var executed = await next();

        var method = context.HttpContext.Request.Method;
        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && executed.Exception is null)
        {
            var cache = context.HttpContext.RequestServices.GetRequiredService<IOutputCacheStore>();
            // Not RequestAborted: the database change is saved, so the eviction must happen even if the admin left.
            await cache.EvictByTagAsync(PublicPageCache.Tag, CancellationToken.None);
        }
    }
}