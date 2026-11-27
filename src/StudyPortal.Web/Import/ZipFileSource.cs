using System.IO.Compression;

using StudyPortal.Application.Content;
using StudyPortal.Application.Import;

namespace StudyPortal.Web.Import;

/// <summary>
/// The PDFs of an import, read from an uploaded zip. Nothing is extracted to disk (so entry names like
/// "../x" can't escape anywhere), and at most <see cref="ResourceFileRules.MaxSizeBytes"/> + 1 bytes of an entry are
/// decompressed, whatever size the zip claims, so a zip bomb only ever produces a "too large" row error.
/// </summary>
public sealed class ZipFileSource : IImportFileSource, IDisposable
{
    private readonly ZipArchive? _zip;
    private readonly Dictionary<string, ZipArchiveEntry> _byPath = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, List<ZipArchiveEntry>> _byName = new(StringComparer.OrdinalIgnoreCase);

    private ZipFileSource(ZipArchive? zip)
    {
        _zip = zip;
        foreach (var entry in zip?.Entries ?? [])
        {
            if (entry.Name.Length == 0)
            {
                continue; // a folder
            }

            _byPath.TryAdd(Normalize(entry.FullName), entry);
            if (!_byName.TryGetValue(entry.Name, out var sameName))
            {
                _byName[entry.Name] = sameName = [];
            }

            sameName.Add(entry);
        }
    }

    /// <summary>No zip was uploaded: every file lookup misses.</summary>
    public static ZipFileSource Empty => new(null);

    public static ZipFileSource Open(string path) => new(ZipFile.OpenRead(path));

    /// <summary>
    /// Matches the CSV name against the entry path ("pdfs/light-1.pdf"), ignoring case. A bare name
    /// ("light-1.pdf") also matches a single entry of that name in any folder, as when a whole folder was zipped.
    /// </summary>
    public Stream? TryOpen(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var key = Normalize(name);

        if (!_byPath.TryGetValue(key, out var entry))
        {
            if (key.Contains('/', StringComparison.Ordinal) || !_byName.TryGetValue(key, out var candidates) || candidates.Count != 1)
            {
                return null;
            }

            entry = candidates[0];
        }

        // ZipArchiveEntry streams can't seek, and the importer needs to: copy into memory, capped.
        var buffer = new MemoryStream();
        using (var source = entry.Open())
        {
            CopyCapped(source, buffer, ResourceFileRules.MaxSizeBytes + 1);
        }

        buffer.Position = 0;
        return buffer;
    }

    public void Dispose() => _zip?.Dispose();

    private static void CopyCapped(Stream source, Stream target, long maxBytes)
    {
        var chunk = new byte[81920];
        long total = 0;
        int read;
        while (total < maxBytes && (read = source.Read(chunk, 0, (int)Math.Min(chunk.Length, maxBytes - total))) > 0)
        {
            target.Write(chunk, 0, read);
            total += read;
        }
    }

    private static string Normalize(string name) => name.Replace('\\', '/').TrimStart('.', '/');
}
