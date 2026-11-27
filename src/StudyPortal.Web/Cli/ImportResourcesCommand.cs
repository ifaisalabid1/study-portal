using StudyPortal.Application.Import;

namespace StudyPortal.Web.Cli;

/// <summary>
/// `dotnet run -- import-resources resources.csv [--files ./pdfs] [--update] [--dry-run]`
/// (or `./StudyPortal.Web import-resources …` on the server). `--template` prints an empty CSV header.
/// </summary>
internal static class ImportResourcesCommand
{
    private const string Usage = """
        Usage: import-resources <file.csv> [--files <folder>] [--update] [--dry-run]
               import-resources --template > resources.csv

          --files <folder>  Where the PDFs named in the files column are (default: the CSV's folder).
          --update          Update resources whose URL already exists (default: skip them).
                            Blank cells keep the current value; files are added, never removed.
          --dry-run         Check every row and show what would happen, without saving anything.

        Columns: category, type and title are required; the others may be left out.
          category         Category path, e.g. cbse/class-10/science (a subject or a chapter)
          type             Resource type slug, e.g. worksheets
          slug             Built from the title when blank
          year             1990-2100
          language         en (default) or hi
          status           draft (default) or published (needs an intro, plus a body or a file)
          intro, body      HTML, or plain text where a blank line starts a new paragraph
          files            PDF names separated by |, e.g. light-1.pdf|light-2.pdf
          seo_title, seo_description

        If any row is invalid, nothing is imported.
        """;

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        if (args is ["--template"])
        {
            Console.WriteLine(string.Join(',', ResourceImportFormat.Columns));
            return 0;
        }

        if (!TryParse(args, out var csvPath, out var filesFolder, out var options))
        {
            await Console.Error.WriteLineAsync(Usage);
            return 2;
        }

        if (!File.Exists(csvPath))
        {
            await Console.Error.WriteLineAsync($"No such file: {csvPath}");
            return 2;
        }

        filesFolder ??= Path.GetDirectoryName(Path.GetFullPath(csvPath))!;
        if (!Directory.Exists(filesFolder))
        {
            await Console.Error.WriteLineAsync($"No such folder: {filesFolder}");
            return 2;
        }

        await using var scope = services.CreateAsyncScope();
        var importer = scope.ServiceProvider.GetRequiredService<IResourceImporter>();

        ImportReport report;
        var csv = File.OpenRead(csvPath);
        await using (csv.ConfigureAwait(false))
        {
            report = await importer.ImportAsync(csv, new FolderFileSource(filesFolder), options);
        }

        return Print(report, options);
    }

    private static int Print(ImportReport report, ResourceImportOptions options)
    {
        if (report.FileError is not null)
        {
            Console.Error.WriteLine(report.FileError);
            return 1;
        }

        foreach (var row in report.Rows)
        {
            var outcome = Label(row.Outcome, report.Applied);
            var message = row.Message is null ? string.Empty : $"  {row.Message}";
            var line = $"row {row.Row,-4} {outcome,-14} {row.Path}{message}";
            if (row.Outcome is ImportOutcome.Invalid or ImportOutcome.Failed)
            {
                Console.Error.WriteLine(line);
            }
            else
            {
                Console.WriteLine(line);
            }
        }

        Console.WriteLine();
        var invalid = report.Count(ImportOutcome.Invalid);
        if (invalid > 0)
        {
            Console.Error.WriteLine($"{invalid} invalid row(s). Nothing was imported; fix them and run again.");
            return 1;
        }

        var summary = $"{report.Count(ImportOutcome.Created)} created, {report.Count(ImportOutcome.Updated)} updated, "
            + $"{report.Count(ImportOutcome.Skipped)} skipped";

        if (options.DryRun)
        {
            Console.WriteLine($"Dry run, nothing saved. Would be: {summary}.");
            return 0;
        }

        Console.WriteLine($"{summary}, {report.Count(ImportOutcome.Failed)} failed.");
        Console.WriteLine("A running site serves its cached public pages for up to an hour; any admin save or a restart refreshes them now.");
        return report.Succeeded ? 0 : 1;
    }

    private static string Label(ImportOutcome outcome, bool applied) => (outcome, applied) switch
    {
        (ImportOutcome.Invalid, _) => "INVALID",
        (ImportOutcome.Failed, _) => "FAILED",
        (ImportOutcome.Created, true) => "created",
        (ImportOutcome.Updated, true) => "updated",
        (ImportOutcome.Created, false) => "would create",
        (ImportOutcome.Updated, false) => "would update",
        _ => "skipped",
    };

    private static bool TryParse(string[] args, out string csvPath, out string? filesFolder, out ResourceImportOptions options)
    {
        csvPath = string.Empty;
        filesFolder = null;
        var dryRun = false;
        var update = false;

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--dry-run":
                    dryRun = true;
                    break;
                case "--update":
                    update = true;
                    break;
                case "--files" when i + 1 < args.Length:
                    filesFolder = args[++i];
                    break;
                case var arg when !arg.StartsWith("--", StringComparison.Ordinal) && csvPath.Length == 0:
                    csvPath = arg;
                    break;
                default:
                    options = null!;
                    return false;
            }
        }

        options = new ResourceImportOptions(dryRun, update ? ExistingResourceMode.Update : ExistingResourceMode.Skip);
        return csvPath.Length > 0;
    }
}