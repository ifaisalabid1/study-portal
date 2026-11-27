namespace StudyPortal.Application.Files;

/// <summary>
/// Public object storage: Cloudflare R2 in production, a local folder in development.
/// Keys are relative paths made by the app, e.g. "pdf/ab/ab12…ef.pdf".
/// </summary>
public interface IFileStorage
{
    /// <summary>
    /// Uploads, or overwrites, an object. <paramref name="downloadName"/> (ASCII, e.g. "chapter-1.pdf")
    /// is the name browsers use when saving it. Throws <see cref="FileStorageException"/> when the store fails.
    /// </summary>
    Task PutAsync(string key, Stream content, string contentType, string? downloadName, CancellationToken cancellationToken = default);

    /// <summary>Removes an object. A missing key is not an error.</summary>
    Task DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>The URL anyone can open: absolute for R2, root-relative ("/files/…") for the local store.</summary>
    string GetPublicUrl(string key);
}
