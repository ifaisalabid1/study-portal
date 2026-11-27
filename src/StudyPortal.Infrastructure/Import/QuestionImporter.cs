using System.Net;
using System.Text.RegularExpressions;

using CsvHelper;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using StudyPortal.Application.Common;
using StudyPortal.Application.Import;
using StudyPortal.Application.Questions;
using StudyPortal.Application.Routing;
using StudyPortal.Application.Taxonomy;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Questions;
using StudyPortal.Domain.Taxonomy;
using StudyPortal.Infrastructure.Persistence;

using static StudyPortal.Infrastructure.Import.ImportText;

namespace StudyPortal.Infrastructure.Import;

internal sealed partial class QuestionImporter(
    AppDbContext db,
    ITaxonomyProvider taxonomy,
    IQuestionAdminQueries adminQueries,
    IRichTextSanitizer sanitizer,
    IServiceScopeFactory scopes) : IQuestionImporter
{
    private const int PreviewLength = 60;

    public async Task<ImportReport> ImportAsync(
        Stream csv,
        ImportOptions options,
        IProgress<ImportProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(csv);
        ArgumentNullException.ThrowIfNull(options);

        List<(int Row, QuestionCsvRow Cells)> records;
        try
        {
            records = Read(csv);
        }
        catch (InvalidDataException ex)
        {
            return new ImportReport([], Applied: false, ex.Message);
        }
        catch (CsvFormatException ex)
        {
            return new ImportReport([], Applied: false, $"The CSV can't be read: {ex.Message}");
        }

        if (records.Count == 0)
        {
            return new ImportReport([], Applied: false, "The CSV has a header but no question rows.");
        }

        var tree = await taxonomy.GetAsync(cancellationToken).ConfigureAwait(false);
        var plans = new List<RowPlan>(records.Count);
        var results = new List<ImportRowResult>(records.Count);

        foreach (var (row, cells) in records)
        {
            var (plan, errors) = Parse(row, cells, tree);
            if (plan is null)
            {
                results.Add(new ImportRowResult(row, $"{cells.Chapter.Trim('/')}/{PageResolver.McqSegment}", ImportOutcome.Invalid, string.Join("; ", errors)));
                continue;
            }

            plans.Add(plan);
            results.Add(new ImportRowResult(row, plan.Path, ImportOutcome.Created, plan.Preview)); // refined below
        }

        await MatchExistingAsync(plans, options.Existing, results, cancellationToken).ConfigureAwait(false);

        if (options.DryRun || results.Any(r => r.Outcome == ImportOutcome.Invalid))
        {
            return new ImportReport(InRowOrder(results), Applied: false);
        }

        var toSave = plans.Where(p => !p.Skip).ToList();
        progress?.Report(new ImportProgress(0, toSave.Count, null));

        for (var i = 0; i < toSave.Count; i++)
        {
            var result = await SaveAsync(toSave[i], cancellationToken).ConfigureAwait(false);
            Replace(results, result);
            progress?.Report(new ImportProgress(i + 1, toSave.Count, result));
        }

        return new ImportReport(InRowOrder(results), Applied: true);
    }

    private static List<(int Row, QuestionCsvRow Cells)> Read(Stream csv)
    {
        using var reader = CsvReader.Create(csv, new CsvReaderOptions { TrimWhitespace = true }, leaveOpen: true);

        if (!reader.TryValidateHeader<QuestionCsvRow>(out var missing))
        {
            throw MissingColumns(missing, QuestionImportFormat.Columns);
        }

        var records = new List<(int, QuestionCsvRow)>();
        while (reader.Read())
        {
            var cells = reader.GetRecord<QuestionCsvRow>();
            if (!cells.IsBlank())
            {
                records.Add(((int)reader.RowNumber + 1, cells)); // + 1: the header is spreadsheet row 1
            }
        }

        return records;
    }

    /// <summary>
    /// Checks the cells that don't depend on an existing question. The options are checked later, once it is known
    /// whether the row updates a question (blank option cells then keep its options).
    /// </summary>
    private (RowPlan? Plan, List<string> Errors) Parse(int row, QuestionCsvRow cells, TaxonomySnapshot tree)
    {
        var errors = new List<string>();

        var chapterPath = cells.Chapter.Trim('/').ToLowerInvariant();
        var chapter = tree.FindByPath(chapterPath);
        if (chapter is null)
        {
            errors.Add(chapterPath.Length == 0 ? "chapter is required" : $"no chapter '{chapterPath}'");
        }
        else if (chapter.Kind != CategoryKind.Chapter)
        {
            errors.Add($"'{chapterPath}' is a {chapter.Kind.ToString().ToLowerInvariant()}; questions go in a chapter");
        }

        // Sanitized here (the editor does it again) so the duplicate check compares what will be stored.
        var stem = sanitizer.Sanitize(ToHtml(cells.Question));
        if (stem is null)
        {
            errors.Add(string.IsNullOrWhiteSpace(cells.Question) ? "question is required" : "question is empty once unsafe HTML is removed");
        }
        else if (stem.Length > Question.StemMaxLength)
        {
            errors.Add($"question is longer than {Question.StemMaxLength} characters");
        }

        QuestionType? type = null;
        if (Blank(cells.Type) is { } typeCell)
        {
            type = ParseType(typeCell);
            if (type is null)
            {
                errors.Add($"type '{typeCell}' must be single, multiple, true-false or assertion-reason");
            }
        }

        Difficulty? difficulty = null;
        if (Blank(cells.Difficulty) is { } difficultyCell)
        {
            if (Enum.TryParse<Difficulty>(difficultyCell, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) && !char.IsDigit(difficultyCell[0]))
            {
                difficulty = parsed;
            }
            else
            {
                errors.Add($"difficulty '{difficultyCell}' must be easy, medium or hard");
            }
        }

        ContentStatus? status = null;
        if (Blank(cells.Status) is { } statusCell)
        {
            status = statusCell.ToLowerInvariant() switch
            {
                "draft" => ContentStatus.Draft,
                "published" => ContentStatus.Published,
                _ => null,
            };
            if (status is null)
            {
                errors.Add($"status '{statusCell}' must be draft or published");
            }
        }

        var explanation = ToHtml(cells.Explanation);
        if (explanation?.Length > Question.ExplanationMaxLength)
        {
            errors.Add($"explanation is longer than {Question.ExplanationMaxLength} characters");
        }

        var source = Blank(cells.Source);
        if (source?.Length > Question.SourceMaxLength)
        {
            errors.Add($"source is longer than {Question.SourceMaxLength} characters");
        }

        var optionCells = cells.Options().Select(ToInlineHtml).ToArray();
        for (var i = 0; i < optionCells.Length; i++)
        {
            if (optionCells[i]?.Length > QuestionOption.TextMaxLength)
            {
                errors.Add($"option {QuestionImportFormat.OptionColumns[i]} is longer than {QuestionOption.TextMaxLength} characters");
            }
        }

        if (errors.Count > 0 || chapter is null || stem is null)
        {
            return (null, errors);
        }

        var plan = new RowPlan(row, chapter.Id, $"{chapter.Path}/{PageResolver.McqSegment}", stem)
        {
            Type = type,
            Difficulty = difficulty,
            Status = status,
            ExplanationHtml = explanation,
            Source = source,
            OptionCells = optionCells,
            Answer = Blank(cells.Answer),
        };
        return (plan, errors);
    }

    /// <summary>
    /// Finds rows whose question already exists in its chapter (or appears earlier in the file), decides skip or
    /// update, and checks the options against the type each row will end up with.
    /// </summary>
    private async Task MatchExistingAsync(
        List<RowPlan> plans, ExistingRowMode mode, List<ImportRowResult> results, CancellationToken cancellationToken)
    {
        var chapterIds = plans.Select(p => p.CategoryId).Distinct().ToList();
        var stored = await db.Questions
            .AsNoTracking()
            .Where(q => chapterIds.Contains(q.CategoryId))
            .Select(q => new { q.Id, q.CategoryId, q.StemHtml })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var existing = new Dictionary<(int, string), int>();
        foreach (var question in stored)
        {
            existing.TryAdd((question.CategoryId, Key(question.StemHtml)), question.Id);
        }

        var firstRowByKey = new Dictionary<(int, string), int>();
        foreach (var plan in plans)
        {
            var key = (plan.CategoryId, Key(plan.StemHtml));
            if (!firstRowByKey.TryAdd(key, plan.Row))
            {
                Replace(results, Invalid(plan, $"same question as row {firstRowByKey[key]} in this chapter"));
                continue;
            }

            QuestionForEdit? current = null;
            if (existing.TryGetValue(key, out var id))
            {
                plan.ExistingId = id;
                if (mode == ExistingRowMode.Skip)
                {
                    plan.Skip = true;
                    Replace(results, new ImportRowResult(plan.Row, plan.Path, ImportOutcome.Skipped, $"already exists (#{id}) · {plan.Preview}"));
                    continue;
                }

                current = await adminQueries.GetAsync(id, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Question {id} disappeared during the import.");
            }

            if (ResolveOptions(plan, current) is { } problem)
            {
                Replace(results, Invalid(plan, problem));
                continue;
            }

            if (current is not null)
            {
                Replace(results, new ImportRowResult(plan.Row, plan.Path, ImportOutcome.Updated, $"#{id} · {plan.Preview}"));
            }
        }
    }

    /// <summary>
    /// Works out the row's final type and options (blank cells of an update keep the current ones) and checks them
    /// against the domain's rules, so a broken row is reported before anything is saved. Returns the problem, or null.
    /// </summary>
    private static string? ResolveOptions(RowPlan plan, QuestionForEdit? current)
    {
        if (current is not null)
        {
            plan.Difficulty ??= current.Difficulty;
            plan.ExplanationHtml ??= current.ExplanationHtml;
            plan.Source ??= current.Source;
        }

        var type = plan.Type ?? current?.Type ?? QuestionType.SingleChoice;
        plan.Type = type;

        var cellsGiven = plan.OptionCells.Any(c => c is not null);
        if (!cellsGiven && plan.Answer is null)
        {
            if (current is null)
            {
                return "answer is required";
            }

            if (type != current.Type)
            {
                return "give the options and the answer when changing the type";
            }

            plan.Options = current.Options; // update without option cells: keep them
            return null;
        }

        if (plan.Answer is null)
        {
            return "answer is required";
        }

        // True/False and Assertion–Reason may leave the option cells blank: their standard wording is used.
        var texts = cellsGiven
            ? plan.OptionCells
            : [.. StandardOptions.For(type).Select(t => (string?)WebUtility.HtmlEncode(t))];
        if (texts.Length == 0)
        {
            return "fill in the options (a, b, …)";
        }

        var correct = ParseAnswer(plan.Answer, type, out var answerError);
        if (answerError is not null)
        {
            return answerError;
        }

        foreach (var index in correct)
        {
            if (index >= texts.Length || texts[index] is null)
            {
                return $"the answer is {QuestionImportFormat.OptionColumns[index].ToUpperInvariant()} but option {QuestionImportFormat.OptionColumns[index]} is empty";
            }
        }

        var options = new List<OptionData>();
        for (var i = 0; i < texts.Length; i++)
        {
            if (texts[i] is { } text)
            {
                options.Add(new OptionData(text, correct.Contains(i)));
            }
        }

        var (min, max) = type switch
        {
            QuestionType.TrueFalse => (2, 2),
            QuestionType.AssertionReason => (4, 4),
            _ => (Question.MinOptions, Question.MaxOptions),
        };
        if (options.Count < min || options.Count > max)
        {
            return min == max
                ? $"{Label(type)} question needs exactly {min} options, not {options.Count}"
                : $"give between {min} and {max} options, not {options.Count}";
        }

        if (type != QuestionType.MultipleChoice && correct.Count != 1)
        {
            return $"{Label(type)} question has exactly one correct answer; use type multiple for more";
        }

        plan.Options = options;
        return null;
    }

    /// <summary>"B", "a, c", "A|C" or "AC" → option indexes. A true/false question also takes "true" or "false".</summary>
    private static HashSet<int> ParseAnswer(string answer, QuestionType type, out string? error)
    {
        error = null;
        var word = answer.Trim().ToLowerInvariant();
        if (type == QuestionType.TrueFalse && word is "true" or "false" or "t" or "f")
        {
            return [word.StartsWith('t') ? 0 : 1];
        }

        var indexes = new HashSet<int>();
        foreach (var c in AnswerSeparators().Replace(word, string.Empty))
        {
            var index = c - 'a';
            if (index < 0 || index >= QuestionImportFormat.OptionColumns.Count)
            {
                error = $"answer '{answer}' must be option letters A–F, e.g. B or A,C";
                return [];
            }

            indexes.Add(index);
        }

        if (indexes.Count == 0)
        {
            error = "answer is required";
        }

        return indexes;
    }

    private static QuestionType? ParseType(string cell) =>
        TypeSeparators().Replace(cell.ToLowerInvariant(), string.Empty) switch
        {
            "single" or "singlechoice" or "mcq" => QuestionType.SingleChoice,
            "multiple" or "multiplechoice" or "multiplecorrect" => QuestionType.MultipleChoice,
            "truefalse" or "tf" => QuestionType.TrueFalse,
            "assertionreason" or "ar" => QuestionType.AssertionReason,
            _ => null,
        };

    /// <summary>The type with its article, to start a message: "an assertion-reason".</summary>
    private static string Label(QuestionType type) => type switch
    {
        QuestionType.TrueFalse => "a true/false",
        QuestionType.AssertionReason => "an assertion-reason",
        QuestionType.MultipleChoice => "a multiple",
        _ => "a single",
    };

    /// <summary>Saves one row in its own DI scope, so a failed row leaves no tracked changes behind for the next one.</summary>
    private async Task<ImportRowResult> SaveAsync(RowPlan plan, CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var editor = scope.ServiceProvider.GetRequiredService<IQuestionEditor>();
            var data = new QuestionData(
                plan.CategoryId,
                plan.Type!.Value,
                plan.Difficulty ?? Difficulty.Medium,
                plan.StemHtml,
                plan.ExplanationHtml,
                plan.Source,
                plan.Options!);

            var created = plan.ExistingId is null;
            try
            {
                var id = plan.ExistingId ?? 0;
                if (created)
                {
                    id = await editor.CreateAsync(data, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await editor.UpdateAsync(id, data, cancellationToken).ConfigureAwait(false);
                }

                if (plan.Status is { } status && (!created || status != ContentStatus.Draft))
                {
                    await editor.SetStatusAsync(id, status, cancellationToken).ConfigureAwait(false);
                }

                var outcome = created ? ImportOutcome.Created : ImportOutcome.Updated;
                return new ImportRowResult(plan.Row, plan.Path, outcome, $"#{id} · {plan.Preview}");
            }
            catch (DomainException ex)
            {
                return new ImportRowResult(plan.Row, plan.Path, ImportOutcome.Failed, ex.Message);
            }
        }
    }

    /// <summary>The question as lower-case plain text with single spaces: formatting doesn't make it a new question.</summary>
    private static string Key(string html) =>
        Whitespace().Replace(WebUtility.HtmlDecode(Tags().Replace(html, " ")), " ").Trim().ToLowerInvariant();

    private static ImportRowResult Invalid(RowPlan plan, string message)
    {
        plan.Skip = true;
        return new ImportRowResult(plan.Row, plan.Path, ImportOutcome.Invalid, message);
    }

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"[\s,;|/]+", RegexOptions.CultureInvariant)]
    private static partial Regex AnswerSeparators();

    [GeneratedRegex(@"[\s\-_/]+", RegexOptions.CultureInvariant)]
    private static partial Regex TypeSeparators();

    /// <summary>A parsed row. Its type and options are settled by <see cref="ResolveOptions"/>.</summary>
    private sealed class RowPlan(int row, int categoryId, string path, string stemHtml)
    {
        public int Row { get; } = row;
        public int CategoryId { get; } = categoryId;
        public string Path { get; } = path;
        public string StemHtml { get; } = stemHtml;

        /// <summary>The question as plain text, shortened, to tell rows apart in the report.</summary>
        public string Preview
        {
            get
            {
                var text = Whitespace().Replace(WebUtility.HtmlDecode(Tags().Replace(StemHtml, " ")), " ").Trim();
                return text.Length <= PreviewLength ? $"“{text}”" : $"“{text[..PreviewLength].TrimEnd()}…”";
            }
        }

        public QuestionType? Type { get; set; }
        public Difficulty? Difficulty { get; set; }

        /// <summary>Null: a new question stays a draft, an existing one keeps its status.</summary>
        public ContentStatus? Status { get; set; }

        public string? ExplanationHtml { get; set; }
        public string? Source { get; set; }

        /// <summary>The a–f cells as HTML, null where blank.</summary>
        public string?[] OptionCells { get; init; } = [];

        public string? Answer { get; init; }

        /// <summary>Set by <see cref="ResolveOptions"/>.</summary>
        public IReadOnlyList<OptionData>? Options { get; set; }

        public int? ExistingId { get; set; }

        /// <summary>Not saved: skipped because it exists, or invalid.</summary>
        public bool Skip { get; set; }
    }
}