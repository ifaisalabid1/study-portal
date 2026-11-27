using System.Net;
using System.Text.RegularExpressions;

namespace StudyPortal.Infrastructure.Content;

/// <summary>Plain text from our own sanitized HTML (no scripts or styles left), for previews and the search index.</summary>
internal static partial class HtmlText
{
    /// <summary>"&lt;p&gt;Which gas &lt;em&gt;is&lt;/em&gt;&lt;/p&gt;&lt;p&gt;used&lt;/p&gt;" → "Which gas is used".</summary>
    public static string ToPlainText(string? html)
    {
        if (string.IsNullOrEmpty(html))
        {
            return string.Empty;
        }

        // A tag becomes a space, so "<p>one</p><p>two</p>" doesn't turn into "onetwo".
        var text = WebUtility.HtmlDecode(Tags().Replace(html, " "));
        return Whitespace().Replace(text, " ").Trim();
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}