namespace StudyPortal.Application.Import;

public static class QuestionImportFormat
{
    /// <summary>The CSV header, in template order. Only chapter, question and answer are required.</summary>
    public static IReadOnlyList<string> Columns { get; } =
        ["chapter", "question", "type", "a", "b", "c", "d", "e", "f", "answer", "explanation", "difficulty", "source", "status"];

    /// <summary>The option columns, in order. The answer refers to them by letter.</summary>
    public static IReadOnlyList<string> OptionColumns { get; } = ["a", "b", "c", "d", "e", "f"];
}

/// <summary>
/// Bulk-creates MCQs from a CSV. A question is identified by its chapter and its text (case and spacing ignored),
/// so importing the same file twice doesn't duplicate it. Every row is validated first; rows are then saved one by one
/// through <c>IQuestionEditor</c>, so the same rules and sanitizing apply as in the admin pages.
/// </summary>
public interface IQuestionImporter
{
    /// <param name="progress">Told the row count once validation passes, then after every saved row.</param>
    Task<ImportReport> ImportAsync(
        Stream csv,
        ImportOptions options,
        IProgress<ImportProgress>? progress = null,
        CancellationToken cancellationToken = default);
}