using System.Text.RegularExpressions;

namespace StudyPortal.Application.Search;

/// <summary>Turns what a visitor typed into a safe FTS5 query.</summary>
public static partial class SearchQuery
{
    public const int MaxLength = 100;

    /// <summary>How many of the best matches a search looks at (10 pages of 20).</summary>
    public const int MaxResults = 200;
    private const int MaxTerms = 8;

    /// <summary>
    /// "Class 10 sci" → <c>"class" "10" "sci"*</c>: every word quoted, so FTS5 operators (AND, NEAR, -, :, ^, quotes)
    /// typed by a visitor are plain words and can't cause a syntax error. The last word is a prefix, for half-typed
    /// words. Null when nothing searchable is left.
    /// </summary>
    public static string? ToFts5(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var text = input.Length > MaxLength ? input[..MaxLength] : input;
        var words = Words().Matches(text).Take(MaxTerms).Select(m => m.Value.ToLowerInvariant()).ToList();
        if (words.Count == 0)
        {
            return null;
        }

        return string.Join(' ', words.Select((word, i) => i == words.Count - 1 ? $"\"{word}\"*" : $"\"{word}\""));
    }

    // The same characters the index tokenizer keeps in a word: letters, numbers, private use and marks.
    [GeneratedRegex(@"[\p{L}\p{N}\p{Co}\p{M}]+")]
    private static partial Regex Words();
}
