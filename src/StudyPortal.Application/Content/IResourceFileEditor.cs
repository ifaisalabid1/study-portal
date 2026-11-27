using StudyPortal.Application.Files;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;

namespace StudyPortal.Application.Content;

public static class ResourceFileRules
{
    public const int MaxSizeMegabytes = 50;
    public const long MaxSizeBytes = MaxSizeMegabytes * 1024L * 1024L;
    public const string PdfContentType = "application/pdf";
}

/// <summary>
/// Adds, removes and orders the PDFs of a resource. Every method saves. A broken rule throws
/// <see cref="DomainException"/>, a storage failure <see cref="FileStorageException"/>; both messages are safe to show.
/// </summary>
public interface IResourceFileEditor
{
    /// <summary>
    /// Checks the upload is a readable PDF within <see cref="ResourceFileRules.MaxSizeBytes"/>, counts its pages,
    /// renders page 1 as a thumbnail, stores both under keys made from its SHA-256 (an identical PDF already stored
    /// for another resource is reused, not uploaded again), and attaches it after the existing files.
    /// <paramref name="content"/> must be seekable. Returns the file id.
    /// </summary>
    Task<int> AttachAsync(int resourceId, string fileName, Stream content, CancellationToken cancellationToken = default);

    /// <summary>Detaches the file. The stored object is deleted once no resource uses it.</summary>
    Task RemoveAsync(int resourceId, int fileId, CancellationToken cancellationToken = default);

    /// <summary>Swaps the file with its previous or next one. Does nothing at either end.</summary>
    Task MoveAsync(int resourceId, int fileId, MoveDirection direction, CancellationToken cancellationToken = default);
}