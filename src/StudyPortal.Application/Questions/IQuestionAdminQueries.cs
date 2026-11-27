using StudyPortal.Application.Common;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Questions;

namespace StudyPortal.Application.Questions;

/// <param name="CategoryId">Includes everything below it: a subject also matches its chapters' questions.</param>
/// <param name="Search">Matches the question text.</param>
public sealed record QuestionFilter(int? CategoryId, ContentStatus? Status, string? Search);

/// <param name="StemPreview">The question as plain text, shortened for a table cell.</param>
public sealed record QuestionAdminRow(
    int Id,
    int CategoryId,
    QuestionType Type,
    Difficulty Difficulty,
    ContentStatus Status,
    string StemPreview,
    DateTime UpdatedAt);

public sealed record QuestionForEdit(
    int Id,
    int CategoryId,
    QuestionType Type,
    Difficulty Difficulty,
    string StemHtml,
    string? ExplanationHtml,
    string? Source,
    ContentStatus Status,
    IReadOnlyList<OptionData> Options);

/// <summary>Admin reads: every status.</summary>
public interface IQuestionAdminQueries
{
    Task<PagedResult<QuestionAdminRow>> ListAsync(
        QuestionFilter filter, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<QuestionForEdit?> GetAsync(int id, CancellationToken cancellationToken = default);
}
