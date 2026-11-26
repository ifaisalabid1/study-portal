using System.Runtime.CompilerServices;

namespace StudyPortal.Domain.Common;

/// <summary>Small helpers so every entity validates strings the same way.</summary>
public static class Guard
{
    /// <summary>Trims and returns <paramref name="value"/>; throws if empty or longer than <paramref name="maxLength"/>.</summary>
    public static string Required(
        string? value,
        int maxLength,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, paramName);
        var trimmed = value.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, maxLength, paramName);
        return trimmed;
    }

    /// <summary>Trims and returns <paramref name="value"/>, or null when blank; throws if too long.</summary>
    public static string? Optional(
        string? value,
        int maxLength,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(trimmed.Length, maxLength, paramName);
        return trimmed;
    }

    /// <summary>For HTML bodies: null when blank, otherwise unchanged (sanitising happens in Infrastructure).</summary>
    public static string? OptionalHtml(string? html) => string.IsNullOrWhiteSpace(html) ? null : html;
}
