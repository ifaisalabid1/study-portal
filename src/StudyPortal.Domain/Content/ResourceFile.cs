using StudyPortal.Domain.Common;

namespace StudyPortal.Domain.Content;

/// <summary>A file (usually a PDF) stored in R2 and attached to a <see cref="Resource"/>.</summary>
public sealed class ResourceFile : AuditableEntity
{
    public const int StorageKeyMaxLength = 300;
    public const int FileNameMaxLength = 200;
    public const int ContentTypeMaxLength = 100;
    public const int Sha256Length = 64;

    public int ResourceId { get; private set; }

    /// <summary>Object key inside the public R2 bucket, e.g. "pdf/ab/ab12…ef.pdf".</summary>
    public string StorageKey { get; private set; } = string.Empty;

    /// <summary>Download name students see, e.g. "ncert-class-10-science-ch1.pdf".</summary>
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public long SizeBytes { get; private set; }
    public string Sha256 { get; private set; } = string.Empty;
    public int SortOrder { get; private set; }

    // Filled in by the background PDF processing job.
    public int? PageCount { get; private set; }
    public string? ThumbnailKey { get; private set; }
    public DateTime? ProcessedAt { get; private set; }

    private ResourceFile() { } // EF Core

    internal ResourceFile(string storageKey, string fileName, string contentType, long sizeBytes, string sha256, int sortOrder)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeBytes);

        sha256 = Guard.Required(sha256, Sha256Length).ToLowerInvariant();
        if (sha256.Length != Sha256Length || !sha256.All(char.IsAsciiHexDigitLower))
        {
            throw new DomainException("SHA-256 must be 64 lower-case hex characters.");
        }

        StorageKey = Guard.Required(storageKey, StorageKeyMaxLength);
        FileName = Guard.Required(fileName, FileNameMaxLength);
        ContentType = Guard.Required(contentType, ContentTypeMaxLength);
        SizeBytes = sizeBytes;
        Sha256 = sha256;
        SortOrder = sortOrder;
    }

    public bool IsProcessed => ProcessedAt is not null;

    public void MarkProcessed(int pageCount, string? thumbnailKey, DateTime utcNow)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageCount);
        PageCount = pageCount;
        ThumbnailKey = Guard.Optional(thumbnailKey, StorageKeyMaxLength);
        ProcessedAt = utcNow;
    }

    public void SetSortOrder(int sortOrder) => SortOrder = sortOrder;
}
