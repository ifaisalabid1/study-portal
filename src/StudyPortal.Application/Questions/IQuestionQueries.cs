using StudyPortal.Application.Common;
using StudyPortal.Domain.Questions;

namespace StudyPortal.Application.Questions;

/// <summary>An option as students see it: deliberately without its "correct" flag, so answers aren't in the page source.</summary>
public sealed record PracticeOption(int Id, string TextHtml);

public sealed record PracticeQuestion(int Id, QuestionType Type, string StemHtml, IReadOnlyList<PracticeOption> Options)
{
    /// <summary>Multiple-correct questions take several answers (checkboxes); the rest take one (radio buttons).</summary>
    public bool AllowsMultipleAnswers => Type == QuestionType.MultipleChoice;
}

/// <summary>The outcome of checking one answer, with what the page needs to explain it.</summary>
public sealed record AnswerCheck(int QuestionId, bool IsCorrect, IReadOnlySet<int> CorrectOptionIds, string? ExplanationHtml);

/// <summary>Public reads for MCQ practice: published questions only.</summary>
public interface IQuestionQueries
{
    Task<int> CountPublishedAsync(int chapterId, CancellationToken cancellationToken = default);

    /// <summary>A chapter's published questions in a stable order (oldest first).</summary>
    Task<PagedResult<PracticeQuestion>> ListPublishedAsync(
        int chapterId, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>Null when the question is not a published question of this chapter.</summary>
    Task<AnswerCheck?> CheckAsync(
        int chapterId, int questionId, IReadOnlyCollection<int> selectedOptionIds, CancellationToken cancellationToken = default);
}