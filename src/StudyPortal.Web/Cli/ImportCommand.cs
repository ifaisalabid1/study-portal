using StudyPortal.Application.Import;

namespace StudyPortal.Web.Cli;

/// <summary>
/// `dotnet run -- import-resources resources.csv [--files ./pdfs] [--update] [--dry-run]` and
/// `dotnet run -- import-questions questions.csv [--update] [--dry-run]`
/// (or `./StudyPortal.Web import-… …` on the server). `--template` prints an empty CSV header.
/// </summary>
internal static class ImportCommand
{
    private const string ResourcesUsage = """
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

    private const string QuestionsUsage = """
        Usage: import-questions <file.csv> [--update] [--dry-run]
               import-questions --template > questions.csv

          --update          Update questions whose text already exists in the chapter (default: skip them).
                            Blank cells keep the current value; blank options and answer keep the options.
          --dry-run         Check every row and show what would happen, without saving anything.

        Columns: chapter, question and answer are required; the others may be left out.
          chapter          Chapter path, e.g. cbse/class-10/science/light
          question         HTML, or plain text where a blank line starts a new paragraph
          type             single (default), multiple, true-false or assertion-reason
          a … f            The options; blank ones are skipped. True/false and assertion-reason
                           questions may leave them all blank to use the standard wording.
          answer           The correct letter(s): B, or A,C for a multiple question (true/false: true or false)
          explanation      HTML or plain text
          difficulty       easy, medium (default) or hard
          source           e.g. CBSE 2024 Board Paper
          status           draft (default) or published

        If any row is invalid, nothing is imported.
        """;

    public static async Task<int> RunAsync(IServiceProvider services, ImportKind kind, string[] args)
    {
        if (args is ["--template"])
        {
            var columns = kind == ImportKind.Resources ? ResourceImportFormat.Columns : QuestionImportFormat.Columns;
            Console.WriteLine(string.Join(',', columns));
            return 0;
        }

        if (!TryParse(kind, args, out var csvPath, out var filesFolder, out var options))
        {
            await Console.Error.WriteLineAsync(kind == ImportKind.Resources ? ResourcesUsage : QuestionsUsage);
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

        ImportReport report;
        var csv = File.OpenRead(csvPath);
        await using (csv.ConfigureAwait(false))
        {
            report = kind == ImportKind.Resources
                ? await scope.ServiceProvider.GetRequiredService<IResourceImporter>()
                    .ImportAsync(csv, new FolderFileSource(filesFolder), options)
                : await scope.ServiceProvider.GetRequiredService<IQuestionImporter>()
                    .ImportAsync(csv, options);
        }

        return Print(report, options);
    }

    private static int Print(ImportReport report, ImportOptions options)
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

    private static bool TryParse(ImportKind kind, string[] args, out string csvPath, out string? filesFolder, out ImportOptions options)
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
                case "--files" when kind == ImportKind.Resources && i + 1 < args.Length:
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

        options = new ImportOptions(dryRun, update ? ExistingRowMode.Update : ExistingRowMode.Skip);
        return csvPath.Length > 0;
    }
}