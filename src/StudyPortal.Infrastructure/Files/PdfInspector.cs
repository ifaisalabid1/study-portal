using System.Runtime.Versioning;

using PDFtoImage;
using PDFtoImage.Exceptions;

using SkiaSharp;

using StudyPortal.Domain.Common;

namespace StudyPortal.Infrastructure.Files;

/// <param name="Thumbnail">Page 1 as a WebP image.</param>
internal sealed record PdfInfo(int PageCount, byte[] Thumbnail);

/// <summary>
/// Opens a PDF with PDFium (through PDFtoImage) to count its pages and render page 1 as a thumbnail.
/// Opening it is also the real validity check: a damaged or password-protected PDF is rejected here.
/// PDFtoImage runs one PDFium call at a time per process, so concurrent uploads simply wait their turn.
/// </summary>
internal static class PdfInspector
{
    public const string ThumbnailContentType = "image/webp";

    // Shown at about 120–240 CSS px, so 480 px stays sharp on 2x screens. Lossy WebP keeps a page near 5–30 KB.
    private const int ThumbnailWidth = 480;
    private const int ThumbnailQuality = 75;

    /// <summary>Reads <paramref name="pdf"/> from the start and leaves it open, rewound.</summary>
    public static PdfInfo Inspect(Stream pdf, string displayName)
    {
        ArgumentNullException.ThrowIfNull(pdf);

        try
        {
            // PDFium has native builds for these only (CA1416). Linux is what the VPS runs.
            if (OperatingSystem.IsLinux() || OperatingSystem.IsWindows() || OperatingSystem.IsMacOS())
            {
                return Render(pdf, displayName);
            }

            throw new PlatformNotSupportedException("PDF processing needs Linux, Windows or macOS.");
        }
        catch (Exception ex) when (ex is PdfPasswordProtectedException or PdfUnsupportedSecuritySchemeException)
        {
            throw new DomainException($"'{displayName}' is password-protected. Upload a copy without a password.", ex);
        }
        catch (PdfException ex)
        {
            throw new DomainException($"'{displayName}' is damaged or not a valid PDF.", ex);
        }
        finally
        {
            pdf.Position = 0;
        }
    }

    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("windows")]
    [SupportedOSPlatform("macos")]
    private static PdfInfo Render(Stream pdf, string displayName)
    {
        pdf.Position = 0;
        var pageCount = Conversion.GetPageCount(pdf, leaveOpen: true);
        if (pageCount == 0)
        {
            throw new DomainException($"'{displayName}' has no pages.");
        }

        pdf.Position = 0;
        using var page = Conversion.ToImage(
            pdf, page: 0, leaveOpen: true, options: new RenderOptions(Width: ThumbnailWidth, WithAspectRatio: true));
        using var webp = page.Encode(SKEncodedImageFormat.Webp, ThumbnailQuality);

        return new PdfInfo(pageCount, webp.ToArray());
    }
}