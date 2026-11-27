using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Common;
using StudyPortal.Application.Questions;
using StudyPortal.Domain.Common;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Questions;

internal sealed class QuestionQueries(AppDbContext db) : IQuestionQueries
{
    private const int MaxPageSize = 100;

    public Task<int> CountPublishedAsync(int chapterId, CancellationToken cancellationToken = default) =>
        db.Questions.CountAsync(q => q.CategoryId == chapterId && q.Status == ContentStatus.Published, cancellationToken);

    public async Task<PagedResult<PracticeQuestion>> ListPublishedAsync(
        int chapterId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = db.Questions
            .AsNoTracking()
            .Where(q => q.CategoryId == chapterId && q.Status == ContentStatus.Published);

        var total = await query.CountAsync(cancellationToken).ConfigureAwait(false);

        var items = await query
            .OrderBy(q => q.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(q => new PracticeQuestion(
                q.Id,
                q.Type,
                q.StemHtml,
                q.Options.OrderBy(o => o.SortOrder).Select(o => new PracticeOption(o.Id, o.TextHtml)).ToList()))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PagedResult<PracticeQuestion>(items, page, pageSize, total);
    }

    public async Task<AnswerCheck?> CheckAsync(
        int chapterId, int questionId, IReadOnlyCollection<int> selectedOptionIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(selectedOptionIds);

        var question = await db.Questions
            .AsNoTracking()
            .Include(q => q.Options)
            .SingleOrDefaultAsync(
                q => q.Id == questionId && q.CategoryId == chapterId && q.Status == ContentStatus.Published,
                cancellationToken)
            .ConfigureAwait(false);

        if (question is null)
        {
            return null;
        }

        return new AnswerCheck(
            question.Id,
            question.IsCorrectAnswer(selectedOptionIds),
            question.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToHashSet(),
            question.ExplanationHtml);
    }
}
