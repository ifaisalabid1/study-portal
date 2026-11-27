using StudyPortal.Domain.Common;
using StudyPortal.Domain.Taxonomy;

namespace StudyPortal.Domain.Questions;

/// <summary>An MCQ in the question bank. Belongs to a chapter; reused by practice pages and mock tests.</summary>
public sealed class Question : AuditableEntity
{
    public const int StemMaxLength = 20_000;
    public const int ExplanationMaxLength = 20_000;
    public const int SourceMaxLength = 200;
    public const int MinOptions = 2;
    public const int MaxOptions = 6;

    private readonly List<QuestionOption> _options = [];

    public int CategoryId { get; private set; }
    public Category Category { get; private set; } = null!;

    public QuestionType Type { get; private set; }
    public string StemHtml { get; private set; } = string.Empty;
    public string? ExplanationHtml { get; private set; }
    public Difficulty Difficulty { get; private set; }

    /// <summary>Where it came from, e.g. "CBSE 2024 Board Paper". Optional.</summary>
    public string? Source { get; private set; }
    public ContentStatus Status { get; private set; }

    public IReadOnlyCollection<QuestionOption> Options => _options.AsReadOnly();

    private Question() { } // EF Core

    public static Question Create(
        Category chapter,
        QuestionType type,
        string stemHtml,
        IReadOnlyList<QuestionOptionInput> options,
        Difficulty difficulty = Difficulty.Medium,
        string? explanationHtml = null,
        string? source = null)
    {
        var question = new Question { Status = ContentStatus.Draft };
        question.MoveTo(chapter);
        question.Update(stemHtml, explanationHtml, difficulty, source);
        question.ReplaceOptions(type, options);
        return question;
    }

    public void MoveTo(Category chapter)
    {
        ArgumentNullException.ThrowIfNull(chapter);
        if (chapter.Kind != CategoryKind.Chapter)
        {
            throw new DomainException("Questions can only be added to a chapter.");
        }

        Category = chapter;
        CategoryId = chapter.Id;
    }

    public bool IsPublished => Status == ContentStatus.Published;

    public void Update(string stemHtml, string? explanationHtml, Difficulty difficulty, string? source)
    {
        StemHtml = Guard.Required(stemHtml, StemMaxLength);
        ExplanationHtml = Guard.Optional(explanationHtml, ExplanationMaxLength);
        Difficulty = difficulty;
        Source = Guard.Optional(source, SourceMaxLength);
    }

    /// <summary>
    /// Sets the type and its options together, because the option rules depend on the type.
    /// Unchanged options are kept as they are, so their ids (which a student's open page posts back) stay valid.
    /// </summary>
    public void ReplaceOptions(QuestionType type, IReadOnlyList<QuestionOptionInput> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ValidateOptions(type, options);
        Type = type;

        var current = _options.OrderBy(o => o.SortOrder).Select(o => new QuestionOptionInput(o.TextHtml, o.IsCorrect));
        if (current.SequenceEqual(options))
        {
            return;
        }

        _options.Clear();
        for (var i = 0; i < options.Count; i++)
        {
            _options.Add(new QuestionOption(options[i].TextHtml, options[i].IsCorrect, i));
        }
    }

    /// <summary>True when the selected option ids are exactly the correct ones.</summary>
    public bool IsCorrectAnswer(IReadOnlyCollection<int> selectedOptionIds)
    {
        ArgumentNullException.ThrowIfNull(selectedOptionIds);
        var correct = _options.Where(o => o.IsCorrect).Select(o => o.Id).ToHashSet();
        return correct.SetEquals(selectedOptionIds);
    }

    public void Publish() => Status = ContentStatus.Published;

    public void Unpublish() => Status = ContentStatus.Draft;

    public void Archive() => Status = ContentStatus.Archived;

    private static void ValidateOptions(QuestionType type, IReadOnlyList<QuestionOptionInput> options)
    {
        var (min, max) = type switch
        {
            QuestionType.TrueFalse => (2, 2),
            QuestionType.AssertionReason => (4, 4),
            _ => (MinOptions, MaxOptions),
        };

        if (options.Count < min || options.Count > max)
        {
            throw new DomainException(min == max
                ? $"This type of question needs exactly {min} options."
                : $"Add between {min} and {max} options.");
        }

        var correctCount = options.Count(o => o.IsCorrect);
        var valid = type == QuestionType.MultipleChoice ? correctCount >= 1 : correctCount == 1;
        if (!valid)
        {
            throw new DomainException(type == QuestionType.MultipleChoice
                ? "Mark at least one option as correct."
                : "Mark exactly one option as correct.");
        }
    }
}
