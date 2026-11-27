using System.Globalization;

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
}