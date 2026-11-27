using Ganss.Xss;

using StudyPortal.Application.Common;

namespace StudyPortal.Infrastructure.Content;

/// <summary>
/// An allow-list that matches what the admin editor (TipTap: StarterKit, link, image, table) produces.
/// Anything else — scripts, event handlers, styles, iframes, javascript: URLs — is removed.
/// Thread-safe once built, so it is registered as a singleton.
/// </summary>
internal sealed class RichTextSanitizer : IRichTextSanitizer
{
    private static readonly string[] Tags =
    [
        "p", "br", "hr", "h2", "h3", "h4",
        "strong", "b", "em", "i", "u", "s", "sub", "sup", "code", "pre", "blockquote",
        "ul", "ol", "li",
        "a", "img",
        "table", "thead", "tbody", "tfoot", "tr", "th", "td",
    ];

    /// <summary>Removed together with everything inside them (the rest keep their text).</summary>
    private static readonly HashSet<string> DropWithContent =
        new(["script", "style", "template", "noscript", "iframe", "object", "embed", "svg", "math", "textarea", "select"], StringComparer.OrdinalIgnoreCase);

    private static readonly string[] Attributes = ["href", "src", "alt", "title", "width", "height", "start", "colspan", "rowspan"];

    private readonly HtmlSanitizer _sanitizer;

    public RichTextSanitizer()
    {
        var options = HtmlSanitizerOptions.Empty();
        options.AllowedTags.UnionWith(Tags);
        options.AllowedAttributes.UnionWith(Attributes);
        options.UriAttributes.UnionWith(["href", "src"]);
        options.AllowedSchemes.UnionWith(["https", "http", "mailto"]);

        // A disallowed wrapper (e.g. <h1>, <div>, <span>) loses its tag but keeps its text.
        _sanitizer = new HtmlSanitizer(options) { KeepChildNodes = true };
        _sanitizer.RemovingTag += (_, e) =>
        {
            if (DropWithContent.Contains(e.Tag.LocalName))
            {
                e.Tag.InnerHtml = string.Empty;
            }
        };
    }

    public string? Sanitize(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var clean = _sanitizer.Sanitize(html).Trim();
        return clean is "" or "<p></p>" ? null : clean;
    }
}
