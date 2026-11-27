using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;

using Microsoft.Extensions.Options;

using StudyPortal.Application.Files;

namespace StudyPortal.Infrastructure.Files;

/// <summary>Cloudflare R2 through its S3-compatible API. Objects are public through <see cref="R2StorageOptions.PublicBaseUrl"/>.</summary>
internal sealed class R2FileStorage(IAmazonS3 s3, IOptions<FileStorageOptions> options) : IFileStorage
{
    // Keys are content-addressed (they contain the SHA-256), so an object never changes once written.
    private const string ImmutableCacheControl = "public, max-age=31536000, immutable";

    private readonly R2StorageOptions _r2 = options.Value.R2;

    public static AmazonS3Client CreateClient(R2StorageOptions r2)
    {
        ArgumentNullException.ThrowIfNull(r2);

        var config = new AmazonS3Config
        {
            ServiceURL = r2.ServiceUrl.ToString(),
            AuthenticationRegion = "auto",  // R2 ignores regions, but SigV4 needs one
            ForcePathStyle = true,          // the bucket goes in the path; *.r2.cloudflarestorage.com has no per-bucket certificate

            // The SDK's default CRC checksums (trailing headers) are an AWS extension; only send them when an API requires it.
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };

        return new AmazonS3Client(new BasicAWSCredentials(r2.AccessKeyId, r2.SecretAccessKey), config);
    }

    public async Task PutAsync(
        string key, Stream content, string contentType, string? downloadName, CancellationToken cancellationToken = default)
    {
        var request = new PutObjectRequest
        {
            BucketName = _r2.BucketName,
            Key = key,
            InputStream = content,
            AutoCloseStream = false, // the caller owns the stream
            ContentType = contentType,

            // R2 doesn't support the streaming SigV4 that AWSSDK.S3 uses by default (Cloudflare's .NET example).
            DisablePayloadSigning = true,
            DisableDefaultChecksumValidation = true,
        };
        request.Headers.CacheControl = ImmutableCacheControl;
        if (downloadName is not null)
        {
            // Identical PDFs share one object, so the first upload's name is the one browsers save it as.
            request.Headers.ContentDisposition = $"inline; filename=\"{downloadName}\"";
        }

        try
        {
            await s3.PutObjectAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (AmazonServiceException ex)
        {
            throw new FileStorageException("Cloud storage refused the upload. Try again in a minute.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new FileStorageException("Cloud storage couldn't be reached. Try again in a minute.", ex);
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            await s3.DeleteObjectAsync(_r2.BucketName, key, cancellationToken).ConfigureAwait(false);
        }
        catch (AmazonServiceException ex)
        {
            throw new FileStorageException("Cloud storage refused to delete the file.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new FileStorageException("Cloud storage couldn't be reached.", ex);
        }
    }

    public string GetPublicUrl(string key) => $"{_r2.PublicBaseUrl!.AbsoluteUri.TrimEnd('/')}/{key}";
}
