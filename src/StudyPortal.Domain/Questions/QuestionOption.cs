using StudyPortal.Domain.Common;

namespace StudyPortal.Domain.Questions;

public sealed class QuestionOption : Entity
{
    public const int TextMaxLength = 4000;

    public int QuestionId { get; private set; }
    public string TextHtml { get; private set; } = string.Empty;
    public bool IsCorrect { get; private set; }
    public int SortOrder { get; private set; }

    private QuestionOption() { } // EF Core

    internal QuestionOption(string textHtml, bool isCorrect, int sortOrder)
    {
        TextHtml = Guard.Required(textHtml, TextMaxLength);
        IsCorrect = isCorrect;
        SortOrder = sortOrder;
    }
}

/// <summary>Input used to create or replace a question's options.</summary>
public sealed record QuestionOptionInput(string TextHtml, bool IsCorrect);