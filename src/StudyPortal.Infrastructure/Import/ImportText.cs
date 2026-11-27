using System.Net;
using System.Text.RegularExpressions;

using StudyPortal.Application.Import;

namespace StudyPortal.Infrastructure.Import;

/// <summary>Cell and report helpers shared by the CSV importers.</summary>
internal static partial class ImportText
{
    /// <summary>Null for an empty or whitespace cell, else the trimmed text.</summary>
    public static string? Blank(string? cell) => string.IsNullOrWhiteSpace(cell) ? null : cell.Trim();

    /// <summary>HTML is kept as is (the editors sanitize it). Plain text becomes paragraphs: a blank line starts a new one.</summary>
    public static string? ToHtml(string? cell)
    {
        if (string.IsNullOrWhiteSpace(cell))
        {
            return null;
        }

        if (LooksLikeHtml().IsMatch(cell))
        {
            return cell;
        }

        var paragraphs = ParagraphBreak().Split(cell.Trim().ReplaceLineEndings("\n"));
        return string.Concat(paragraphs.Select(p => $"<p>{WebUtility.HtmlEncode(p.Trim()).Replace("\n", "<br>", StringComparison.Ordinal)}</p>"));
    }

    /// <summary>For an option or a one-line cell: HTML kept, plain text encoded without a paragraph around it.</summary>
    public static string? ToInlineHtml(string? cell)
    {
        var text = Blank(cell);
        return text is null || LooksLikeHtml().IsMatch(text) ? text : WebUtility.HtmlEncode(text);
    }

    /// <summary>CsvHelper reports a missing column as "Row.Category ('category')"; show only the header name.</summary>
    public static string ColumnName(string missing) =>
        QuotedName().Match(missing) is { Success: true } match ? match.Groups[1].Value : missing;

    public static InvalidDataException MissingColumns(IEnumerable<string> missing, IReadOnlyList<string> columns) =>
        new($"The CSV is missing the column(s) {string.Join(", ", missing.Select(ColumnName))}. "
            + $"Expected a header like: {string.Join(',', columns)}");

    /// <summary>Puts a row's final result in place of its earlier one.</summary>
    public static void Replace(List<ImportRowResult> results, ImportRowResult result) =>
        results[results.FindIndex(r => r.Row == result.Row)] = result;

    public static List<ImportRowResult> InRowOrder(List<ImportRowResult> results) => [.. results.OrderBy(r => r.Row)];

    [GeneratedRegex(@"\('([^']*)'\)", RegexOptions.CultureInvariant)]
    private static partial Regex QuotedName();

    [GeneratedRegex(@"<\s*[a-zA-Z/!]", RegexOptions.CultureInvariant)]
    private static partial Regex LooksLikeHtml();

    [GeneratedRegex(@"\n[ \t]*\n\s*", RegexOptions.CultureInvariant)]
    private static partial Regex ParagraphBreak();
}