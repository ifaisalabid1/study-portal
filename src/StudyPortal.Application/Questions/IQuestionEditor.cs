using StudyPortal.Domain.Common;
using StudyPortal.Domain.Questions;

namespace StudyPortal.Application.Questions;

/// <summary>
/// One option as typed in the admin form. Its text may hold simple inline HTML (H&lt;sub&gt;2&lt;/sub&gt;O) and is sanitized.
/// Blank options are skipped, so a form can always offer the maximum number of rows.
/// </summary>
public sealed record OptionData(string? TextHtml, bool IsCorrect);

/// <summary>Everything the admin form edits. The HTML fields are sanitized before they are stored.</summary>
public sealed record QuestionData(
    int CategoryId,
    QuestionType Type,
    Difficulty Difficulty,
    string? StemHtml,
    string? ExplanationHtml,
    string? Source,
    IReadOnlyList<OptionData> Options);

/// <summary>
/// Admin writes to the question bank. Every method saves. Rule violations throw
/// <see cref="DomainException"/> with a message that is safe to show.
/// </summary>
public interface IQuestionEditor
{
    /// <summary>Creates a draft in the given chapter. Returns its id.</summary>
    Task<int> CreateAsync(QuestionData question, CancellationToken cancellationToken = default);

    Task UpdateAsync(int id, QuestionData question, CancellationToken cancellationToken = default);

    /// <summary>Only published questions appear on public practice pages.</summary>
    Task SetStatusAsync(int id, ContentStatus status, CancellationToken cancellationToken = default);
}
