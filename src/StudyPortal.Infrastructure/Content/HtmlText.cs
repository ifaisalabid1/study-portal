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

    // Inline tags just vanish ("H<sub>2</sub>O" → "H2O", "<em>light</em>," → "light,"); any other tag becomes
    // a space, so "<p>one</p><p>two</p>" doesn't turn into "onetwo".
    var text = InlineTags().Replace(html, string.Empty);
    text = WebUtility.HtmlDecode(Tags().Replace(text, " "));
    return Whitespace().Replace(text, " ").Trim();
    }

    [GeneratedRegex(@"</?(?:a|abbr|b|code|em|i|mark|s|small|span|strong|sub|sup|u)\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex InlineTags();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}