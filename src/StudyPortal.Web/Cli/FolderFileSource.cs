using StudyPortal.Application.Import;

namespace StudyPortal.Web.Cli;

/// <summary>PDFs named in the CSV, read from a folder. Names can include subfolders but can't climb out of it.</summary>
internal sealed class FolderFileSource : IImportFileSource
{
    private readonly string _root;

    public FolderFileSource(string root) =>
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;

    public Stream? TryOpen(string name)
    {
        var relative = name.Replace('\\', '/'); // a CSV made on Windows
        var path = Path.GetFullPath(Path.Combine(_root, relative));

        if (!path.StartsWith(_root, StringComparison.Ordinal) || !File.Exists(path))
        {
            return null;
        }

        return File.OpenRead(path);
    }
}