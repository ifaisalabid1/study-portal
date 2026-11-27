namespace StudyPortal.Infrastructure.Files;

public enum FileStorageProvider
{
    /// <summary>A folder on disk served at /files. For development only.</summary>
    Local,

    /// <summary>A public Cloudflare R2 bucket.</summary>
    R2,
}

/// <summary>Bound from the "FileStorage" section. R2 keys belong in user-secrets or environment variables.</summary>
public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    public FileStorageProvider Provider { get; set; } = FileStorageProvider.Local;

    /// <summary>Folder for <see cref="FileStorageProvider.Local"/>, relative to the content root.</summary>
    public string LocalPath { get; set; } = "App_Data/uploads";

    public R2StorageOptions R2 { get; set; } = new();

    internal bool IsValid() =>
        Provider switch
        {
            FileStorageProvider.Local => !string.IsNullOrWhiteSpace(LocalPath),
            FileStorageProvider.R2 => R2.IsValid(),
            _ => false,
        };
}

public sealed class R2StorageOptions
{
    /// <summary>The Cloudflare account id (the hex string in the dashboard URL).</summary>
    public string AccountId { get; set; } = string.Empty;

    /// <summary>The Access Key ID of an R2 API token with Object Read &amp; Write on the bucket.</summary>
    public string AccessKeyId { get; set; } = string.Empty;

    public string SecretAccessKey { get; set; } = string.Empty;

    public string BucketName { get; set; } = string.Empty;

    /// <summary>
    /// Public address of the bucket: its custom domain (e.g. https://files.example.com) or the r2.dev URL.
    /// Object URLs are this plus "/" plus the key.
    /// </summary>
    public Uri? PublicBaseUrl { get; set; }

    internal Uri ServiceUrl => new($"https://{AccountId}.r2.cloudflarestorage.com");

    internal bool IsValid() =>
        !string.IsNullOrWhiteSpace(AccountId)
        && !string.IsNullOrWhiteSpace(AccessKeyId)
        && !string.IsNullOrWhiteSpace(SecretAccessKey)
        && !string.IsNullOrWhiteSpace(BucketName)
        && PublicBaseUrl is { IsAbsoluteUri: true, Scheme: "https" };
}
