using System.Security.Cryptography;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using StudyPortal.Application.Content;
using StudyPortal.Application.Files;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Content;
using StudyPortal.Infrastructure.Files;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Content;

internal sealed partial class ResourceFileEditor(
    AppDbContext db,
    IFileStorage storage,
    TimeProvider clock,
    ILogger<ResourceFileEditor> logger) : IResourceFileEditor
{
    // A PDF starts with "%PDF-". Readers accept it anywhere in the first 1 KB, so we do too.
    private const int HeaderWindow = 1024;
    private static ReadOnlySpan<byte> PdfMagic => "%PDF-"u8;

    public async Task<int> AttachAsync(int resourceId, string fileName, Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!content.CanSeek)
        {
            throw new ArgumentException("The upload stream must be seekable.", nameof(content));
        }

        var displayName = Path.GetFileName(fileName);
        var size = content.Length;
        if (size == 0)
        {
            throw new DomainException($"'{displayName}' is empty.");
        }

        if (size > ResourceFileRules.MaxSizeBytes)
        {
            throw new DomainException($"'{displayName}' is larger than {ResourceFileRules.MaxSizeMegabytes} MB.");
        }

        // The browser's Content-Type and the file extension are only claims: look at the bytes.
        if (!await HasPdfHeaderAsync(content, cancellationToken).ConfigureAwait(false))
        {
            throw new DomainException($"'{displayName}' is not a PDF.");
        }

        content.Position = 0;
        var sha256 = Convert.ToHexStringLower(await SHA256.HashDataAsync(content, cancellationToken).ConfigureAwait(false));
        content.Position = 0;

        var resource = await LoadAsync(resourceId, cancellationToken).ConfigureAwait(false);
        resource.EnsureCanAttachFile(sha256); // cheap rules first: nothing is rendered or uploaded for a doomed file

        var downloadName = ToDownloadName(fileName);
        var stored = await db.ResourceFiles
            .AsNoTracking()
            .Where(f => f.Sha256 == sha256 && f.PageCount != null)
            .Select(f => new { f.StorageKey, f.PageCount, f.ThumbnailKey })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        // An identical, processed PDF is already stored (on another resource): reuse its objects and results.
        var key = stored?.StorageKey ?? $"pdf/{sha256[..2]}/{sha256}.pdf";
        var thumbnailKey = stored?.ThumbnailKey;
        var pageCount = stored?.PageCount;
        var uploaded = new List<string>();

        try
        {
            if (stored is null)
            {
                var pdf = PdfInspector.Inspect(content, displayName); // also rejects damaged and password-protected PDFs
                pageCount = pdf.PageCount;
                thumbnailKey = $"thumb/{sha256[..2]}/{sha256}.webp";

                await storage.PutAsync(key, content, ResourceFileRules.PdfContentType, downloadName, cancellationToken)
                    .ConfigureAwait(false);
                uploaded.Add(key);

                using var thumbnail = new MemoryStream(pdf.Thumbnail, writable: false);
                await storage.PutAsync(thumbnailKey, thumbnail, PdfInspector.ThumbnailContentType, downloadName: null, cancellationToken)
                    .ConfigureAwait(false);
                uploaded.Add(thumbnailKey);
            }

            var file = resource.AttachFile(key, downloadName, ResourceFileRules.PdfContentType, size, sha256);
            file.MarkProcessed(pageCount!.Value, thumbnailKey, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return file.Id;
        }
        catch
        {
            // The context is scoped to the request: an unsaved file left tracked here would be saved by the next upload.
            db.ChangeTracker.Clear();
            foreach (var orphan in uploaded)
            {
                await TryDeleteUnusedAsync(orphan).ConfigureAwait(false);
            }

            throw;
        }
    }

    public async Task RemoveAsync(int resourceId, int fileId, CancellationToken cancellationToken = default)
    {
        var resource = await LoadAsync(resourceId, cancellationToken).ConfigureAwait(false);
        var file = resource.Files.SingleOrDefault(f => f.Id == fileId)
            ?? throw new DomainException("That file was already removed.");

        resource.RemoveFile(fileId);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // The row is gone. Objects can be shared by identical PDFs on other resources, so only delete unused ones.
        foreach (var key in new[] { file.StorageKey, file.ThumbnailKey })
        {
            if (key is not null)
            {
                await TryDeleteUnusedAsync(key).ConfigureAwait(false);
            }
        }
    }

    public async Task MoveAsync(int resourceId, int fileId, MoveDirection direction, CancellationToken cancellationToken = default)
    {
        var resource = await LoadAsync(resourceId, cancellationToken).ConfigureAwait(false);
        resource.MoveFile(fileId, up: direction == MoveDirection.Up);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<Resource> LoadAsync(int id, CancellationToken cancellationToken) =>
        await db.Resources
            .Include(r => r.Files)
            .SingleOrDefaultAsync(r => r.Id == id, cancellationToken)
            .ConfigureAwait(false)
        ?? throw new DomainException($"Resource {id} no longer exists.");

    /// <summary>
    /// Deletes the object unless a saved file still uses it. Not cancellable: the request may already be
    /// aborted and the cleanup should still happen. A failure only leaves an orphaned object, so it is logged.
    /// </summary>
    private async Task TryDeleteUnusedAsync(string key)
    {
        try
        {
            var inUse = await db.ResourceFiles
                .AnyAsync(f => f.StorageKey == key || f.ThumbnailKey == key, CancellationToken.None)
                .ConfigureAwait(false);
            if (!inUse)
            {
                await storage.DeleteAsync(key, CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (FileStorageException ex)
        {
            LogOrphanedObject(ex, key);
        }
    }

    private static async Task<bool> HasPdfHeaderAsync(Stream content, CancellationToken cancellationToken)
    {
        content.Position = 0;
        var buffer = new byte[HeaderWindow];
        var read = await content.ReadAtLeastAsync(buffer, HeaderWindow, throwOnEndOfStream: false, cancellationToken)
            .ConfigureAwait(false);
        return buffer.AsSpan(0, read).IndexOf(PdfMagic) >= 0;
    }

    /// <summary>"NCERT Class 10 – Ch 1.PDF" → "ncert-class-10-ch-1.pdf". ASCII only, so it is safe in a Content-Disposition header.</summary>
    private static string ToDownloadName(string fileName)
    {
        var stem = Path.GetFileNameWithoutExtension(Path.GetFileName(fileName));
        try
        {
            return Slug.From(stem).Value + ".pdf";
        }
        catch (Exception ex) when (ex is DomainException or ArgumentException)
        {
            return "document.pdf"; // e.g. a Hindi-only name: nothing is left after slugging
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't delete unused storage object {Key}; it is now orphaned.")]
    private partial void LogOrphanedObject(Exception exception, string key);
}
