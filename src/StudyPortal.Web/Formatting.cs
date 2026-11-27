using System.Globalization;

using Microsoft.AspNetCore.Html;

using StudyPortal.Application.Search;

namespace StudyPortal.Web;

/// <summary>Small display helpers shared by public and admin pages.</summary>
public static class Formatting
{
    private const long Megabyte = 1024 * 1024;

    /// <summary>"640 KB" below 1 MB, otherwise "2.4 MB".</summary>
    public static string FileSize(long bytes) =>
        bytes < Megabyte
            ? string.Create(CultureInfo.InvariantCulture, $"{Math.Max(1, (bytes + 1023) / 1024)} KB")
            : string.Create(CultureInfo.InvariantCulture, $"{bytes / (double)Megabyte:0.0} MB");

    /// <summary>
    /// Search text with <see cref="SearchHighlight"/> markers → HTML with &lt;mark&gt;. Every piece of text is
    /// HTML-encoded; only the &lt;mark&gt; tags themselves are raw, so indexed content can't inject markup.
    /// </summary>
    public static IHtmlContent Highlight(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var html = new HtmlContentBuilder();
        var parts = text.Split(SearchHighlight.Start);
        html.Append(parts[0]);

        foreach (var part in parts.Skip(1))
        {
            var end = part.IndexOf(SearchHighlight.End, StringComparison.Ordinal);
            html.AppendHtml("<mark>");
            html.Append(end < 0 ? part : part[..end]);
            html.AppendHtml("</mark>");
            if (end >= 0)
            {
                html.Append(part[(end + 1)..]);
            }
        }

        return html;
    }
}
