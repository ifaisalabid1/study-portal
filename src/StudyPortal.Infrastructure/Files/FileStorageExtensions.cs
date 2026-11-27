using Amazon.S3;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using StudyPortal.Application.Files;

namespace StudyPortal.Infrastructure.Files;

public static class FileStorageExtensions
{
    /// <summary>Registers <see cref="IFileStorage"/> for the provider chosen in FileStorage:Provider.</summary>
    internal static void AddFileStorage(this IHostApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(FileStorageOptions.SectionName);

        builder.Services.AddOptions<FileStorageOptions>()
            .Bind(section)
            .Validate(
                o => o.IsValid(),
                "FileStorage is incomplete. R2 needs AccountId, AccessKeyId, SecretAccessKey, BucketName and an https PublicBaseUrl.")
            .ValidateOnStart();

        var provider = section.GetValue(nameof(FileStorageOptions.Provider), FileStorageProvider.Local);
        if (provider == FileStorageProvider.R2)
        {
            // One client for the app's lifetime: it pools its HTTP connections.
            builder.Services.AddSingleton<IAmazonS3>(sp =>
                R2FileStorage.CreateClient(sp.GetRequiredService<IOptions<FileStorageOptions>>().Value.R2));
            builder.Services.AddSingleton<IFileStorage, R2FileStorage>();
        }
        else
        {
            builder.Services.AddSingleton<IFileStorage, LocalFileStorage>();
        }
    }

    /// <summary>
    /// Serves the local store at /files. Does nothing when files live in R2.
    /// An endpoint rather than UseStaticFiles: the public catch-all page route would otherwise match /files/… first.
    /// </summary>
    public static IEndpointRouteBuilder MapLocalFileStorage(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        if (endpoints.ServiceProvider.GetRequiredService<IFileStorage>() is LocalFileStorage local)
        {
            var contentTypes = new FileExtensionContentTypeProvider();
            endpoints.MapGet(LocalFileStorage.RequestPath + "/{**key}", (string key) =>
                local.FindFile(key) is { } path && contentTypes.TryGetContentType(path, out var contentType)
                    ? Results.File(path, contentType, enableRangeProcessing: true)
                    : Results.NotFound());
        }

        return endpoints;
    }
}
