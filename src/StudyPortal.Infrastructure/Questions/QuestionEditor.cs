using Microsoft.EntityFrameworkCore;

using StudyPortal.Application.Common;
using StudyPortal.Application.Questions;
using StudyPortal.Domain.Common;
using StudyPortal.Domain.Questions;
using StudyPortal.Domain.Taxonomy;
using StudyPortal.Infrastructure.Persistence;

namespace StudyPortal.Infrastructure.Questions;

internal sealed class QuestionEditor(AppDbContext db, IRichTextSanitizer sanitizer) : IQuestionEditor
{
    public async Task<int> CreateAsync(QuestionData question, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(question);

        var chapter = await LoadChapterAsync(question.CategoryId, cancellationToken).ConfigureAwait(false);
        var (stem, explanation, options) = Clean(question);

        var created = Question.Create(chapter, question.Type, stem, options, question.Difficulty, explanation, question.Source);
        db.Questions.Add(created);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return created.Id;
    }

    public async Task UpdateAsync(int id, QuestionData question, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(question);

        var existing = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing.CategoryId != question.CategoryId)
        {
            existing.MoveTo(await LoadChapterAsync(question.CategoryId, cancellationToken).ConfigureAwait(false));
        }

        var (stem, explanation, options) = Clean(question);
        existing.Update(stem, explanation, question.Difficulty, question.Source);
        existing.ReplaceOptions(question.Type, options);

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SetStatusAsync(int id, ContentStatus status, CancellationToken cancellationToken = default)
    {
        var question = await LoadAsync(id, cancellationToken).ConfigureAwait(false);
        switch (status)
        {
            case ContentStatus.Published:
                question.Publish();
                break;
            case ContentStatus.Draft:
                question.Unpublish();
                break;
            case ContentStatus.Archived:
                question.Archive();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, null);
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Sanitizes the HTML and drops blank option rows (the form always offers the maximum).</summary>
    private (string Stem, string? Explanation, List<QuestionOptionInput> Options) Clean(QuestionData question)
    {
        var stem = sanitizer.Sanitize(question.StemHtml)
            ?? throw new DomainException("Enter the question text.");
        var explanation = sanitizer.Sanitize(question.ExplanationHtml);

        var options = new List<QuestionOptionInput>();
        for (var i = 0; i < question.Options.Count; i++)
        {
            var option = question.Options[i];
            var text = sanitizer.Sanitize(option.TextHtml);
            if (text is null)
            {
                if (option.IsCorrect)
                {
                    throw new DomainException($"Option {i + 1} is marked correct but has no text.");
                }

                continue;
            }

            options.Add(new QuestionOptionInput(text, option.IsCorrect));
        }

        return (stem, explanation, options);
    }

    private async Task<Question> LoadAsync(int id, CancellationToken cancellationToken) =>
        await db.Questions
            .Include(q => q.Options)
            .SingleOrDefaultAsync(q => q.Id == id, cancellationToken)
            .ConfigureAwait(false)
        ?? throw new DomainException($"Question {id} no longer exists.");

    private async Task<Category> LoadChapterAsync(int categoryId, CancellationToken cancellationToken) =>
        await db.Categories.FindAsync([categoryId], cancellationToken).ConfigureAwait(false)
        ?? throw new DomainException($"Category {categoryId} no longer exists.");
}
