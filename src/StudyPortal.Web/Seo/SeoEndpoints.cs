using System.Globalization;
using System.Text;
using System.Xml;

using StudyPortal.Application.Seo;
using StudyPortal.Web.Http;

namespace StudyPortal.Web.Seo;

/// <summary>
/// /robots.txt and the XML sitemaps (https://www.sitemaps.org/protocol.html). They are literal routes,
/// so they win over the Browse catch-all, and slugs can't contain a dot, so no page can clash with them.
/// </summary>
public static class SeoEndpoints
{
    private const string SitemapNamespace = "http://www.sitemaps.org/schemas/sitemap/0.9";

    private static readonly XmlWriterSettings XmlSettings = new() { Async = true, Encoding = new UTF8Encoding(false) };

    public static IEndpointRouteBuilder MapSeoEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapGet("/robots.txt", Robots).CacheOutput(PublicPageCache.PolicyName);
        app.MapGet("/sitemap.xml", SitemapIndexAsync).CacheOutput(PublicPageCache.PolicyName);
        app.MapGet("/sitemap-pages.xml", PagesSitemapAsync).CacheOutput(PublicPageCache.PolicyName);
        app.MapGet("/sitemap-resources-{file:int}.xml", ResourcesSitemapAsync).CacheOutput(PublicPageCache.PolicyName);
        return app;
    }

    private static IResult Robots(HttpRequest request) => Results.Text(
        $"""
        User-agent: *
        Disallow: /admin
        Disallow: /search
        # MCQ answer checks (?q=…&a=…) repeat their practice page.
        Disallow: /*?q=
        Disallow: /*&q=

        Sitemap: {BaseUrl(request)}/sitemap.xml

        """,
        "text/plain; charset=utf-8");

    /// <summary>The index: the pages sitemap, then one file per <see cref="SitemapService.ResourcesPerFile"/> resources.</summary>
    private static async Task SitemapIndexAsync(HttpContext context, SitemapService sitemaps, CancellationToken cancellationToken)
    {
        var files = await sitemaps.CountResourceFilesAsync(cancellationToken);
        var baseUrl = BaseUrl(context.Request);

        await using var xml = await StartAsync(context, "sitemapindex");
        await WriteSitemapAsync(xml, $"{baseUrl}/sitemap-pages.xml");
        for (var file = 1; file <= files; file++)
        {
            await WriteSitemapAsync(xml, $"{baseUrl}/sitemap-resources-{file}.xml");
        }

        await xml.WriteEndDocumentAsync();
    }

    private static async Task PagesSitemapAsync(HttpContext context, SitemapService sitemaps, CancellationToken cancellationToken) =>
        await WriteUrlSetAsync(context, await sitemaps.GetPagesAsync(cancellationToken));

    private static async Task ResourcesSitemapAsync(
        HttpContext context, int file, SitemapService sitemaps, CancellationToken cancellationToken)
    {
        if (file < 1 || file > await sitemaps.CountResourceFilesAsync(cancellationToken))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await WriteUrlSetAsync(context, await sitemaps.GetResourcesAsync(file, cancellationToken));
    }

    private static async Task WriteUrlSetAsync(HttpContext context, IEnumerable<SitemapUrl> urls)
    {
        var baseUrl = BaseUrl(context.Request);

        await using var xml = await StartAsync(context, "urlset");
        foreach (var url in urls)
        {
            await xml.WriteStartElementAsync(null, "url", SitemapNamespace);
            await xml.WriteElementStringAsync(null, "loc", SitemapNamespace, baseUrl + url.Path);
            if (url.LastModified is { } lastModified)
            {
                await xml.WriteElementStringAsync(null, "lastmod", SitemapNamespace,
                    lastModified.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            }

            await xml.WriteEndElementAsync();
        }

        await xml.WriteEndDocumentAsync();
    }

    private static async Task WriteSitemapAsync(XmlWriter xml, string location)
    {
        await xml.WriteStartElementAsync(null, "sitemap", SitemapNamespace);
        await xml.WriteElementStringAsync(null, "loc", SitemapNamespace, location);
        await xml.WriteEndElementAsync();
    }

    private static async Task<XmlWriter> StartAsync(HttpContext context, string root)
    {
        context.Response.ContentType = "application/xml; charset=utf-8";
        var xml = XmlWriter.Create(context.Response.Body, XmlSettings);
        await xml.WriteStartDocumentAsync();
        await xml.WriteStartElementAsync(null, root, SitemapNamespace);
        return xml;
    }

    // Behind the tunnel, the forwarded headers make this the public https address.
    private static string BaseUrl(HttpRequest request) => $"{request.Scheme}://{request.Host}{request.PathBase}";
}