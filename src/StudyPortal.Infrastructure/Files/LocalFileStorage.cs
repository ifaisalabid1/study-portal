using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using StudyPortal.Application.Files;

namespace StudyPortal.Infrastructure.Files;

/// <summary>
/// Development stand-in for R2: objects are files under <see cref="RootPath"/>, served at <see cref="RequestPath"/>
/// by <see cref="FileStorageExtensions.MapLocalFileStorage"/>. The download name is not kept.
/// </summary>
internal sealed class LocalFileStorage : IFileStorage
{
    public const string RequestPath = "/files";

    public LocalFileStorage(IOptions<FileStorageOptions> options, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(environment);

        RootPath = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.Value.LocalPath));
        Directory.CreateDirectory(RootPath);
    }

    public string RootPath { get; }

    public async Task PutAsync(
        string key, Stream content, string contentType, string? downloadName, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        var path = PathOf(key);

        // Write next to the target, then rename: a half-written file is never served.
        var temp = path + ".uploading";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var target = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await using (target.ConfigureAwait(false))
            {
                await content.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
            }

            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }

            throw new FileStorageException("Couldn't save the file to local storage.", ex);
        }
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        var path = PathOf(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public string GetPublicUrl(string key) => $"{RequestPath}/{key}";

    /// <summary>The file for a key from a URL, or null when it is missing or outside the root.</summary>
    internal string? FindFile(string key)
    {
        try
        {
            var path = PathOf(key);
            return File.Exists(path) ? path : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Keys come from the app, but a key must still never point outside the root.</summary>
    private string PathOf(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var path = Path.GetFullPath(Path.Combine(RootPath, key));
        if (!path.StartsWith(RootPath + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Storage key '{key}' leaves the storage folder.", nameof(key));
        }

        return path;
    }
}