using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace StudyPortal.Domain.Common;

/// <summary>
/// A URL segment: lower-case a–z, 0–9 and single hyphens. Immutable value object.
/// </summary>
public sealed partial record Slug
{
    public const int MaxLength = 100;

    public string Value { get; }

    private Slug(string value) => Value = value;

    /// <summary>
    /// Builds a slug from any text ("Class 10 – Science!" → "class-10-science").
    /// Idempotent: passing an existing valid slug returns the same slug.
    /// </summary>
    public static Slug From(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        var normalized = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);

        var builder = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        var slug = NonSlugChars().Replace(builder.ToString(), "-").Trim('-');

        if (slug.Length > MaxLength)
        {
            slug = slug[..MaxLength].TrimEnd('-');
        }

        if (slug.Length == 0)
        {
            throw new DomainException(
                $"Cannot build a URL slug from '{text}'. Enter an English slug manually.");
        }

        return new Slug(slug);
    }

    /// <summary>
    /// Accepts only an already-canonical slug ("class-10"), without transforming it.
    /// Use for untrusted input such as URL segments; returns false instead of throwing.
    /// </summary>
    public static bool TryParse(string? value, [NotNullWhen(true)] out Slug? slug)
    {
        if (!string.IsNullOrEmpty(value) && value.Length <= MaxLength && CanonicalSlug().IsMatch(value))
        {
            slug = new Slug(value);
            return true;
        }

        slug = null;
        return false;
    }

    public override string ToString() => Value;

    [GeneratedRegex("[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonSlugChars();
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex CanonicalSlug();
}
