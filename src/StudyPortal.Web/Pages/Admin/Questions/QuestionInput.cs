using System.ComponentModel.DataAnnotations;

using Microsoft.AspNetCore.Mvc.Rendering;

using StudyPortal.Application.Questions;
using StudyPortal.Domain.Questions;

namespace StudyPortal.Web.Pages.Admin.Questions;

/// <summary>Form fields shared by Create and Edit. The form always shows <see cref="OptionRows"/> option rows; blank ones are ignored.</summary>
public sealed class QuestionInput
{
    public const int OptionRows = Question.MaxOptions;

    [Display(Name = "Chapter"), Required]
    public int? CategoryId { get; set; }

    public QuestionType Type { get; set; } = QuestionType.SingleChoice;

    public Difficulty Difficulty { get; set; } = Difficulty.Medium;

    [Display(Name = "Question")]
    public string? StemHtml { get; set; }

    [Display(Name = "Explanation")]
    public string? ExplanationHtml { get; set; }

    [StringLength(Question.SourceMaxLength)]
    public string? Source { get; set; }

    public List<OptionInput> Options { get; set; } = [];

    /// <summary>Tops the list up to <see cref="OptionRows"/> rows (and drops extra ones a crafted post might add).</summary>
    public QuestionInput WithOptionRows()
    {
        if (Options.Count > OptionRows)
        {
            Options.RemoveRange(OptionRows, Options.Count - OptionRows);
        }

        while (Options.Count < OptionRows)
        {
            Options.Add(new OptionInput());
        }

        return this;
    }

    public QuestionData ToData() => new(
        CategoryId!.Value,
        Type,
        Difficulty,
        StemHtml,
        ExplanationHtml,
        Source,
        [.. Options.Take(OptionRows).Select(o => new OptionData(o.Text, o.IsCorrect))]);

    public static QuestionInput From(QuestionForEdit question)
    {
        ArgumentNullException.ThrowIfNull(question);
        return new QuestionInput
        {
            CategoryId = question.CategoryId,
            Type = question.Type,
            Difficulty = question.Difficulty,
            StemHtml = question.StemHtml,
            ExplanationHtml = question.ExplanationHtml,
            Source = question.Source,
            Options = [.. question.Options.Select(o => new OptionInput { Text = o.TextHtml, IsCorrect = o.IsCorrect })],
        }.WithOptionRows();
    }

    /// <summary>A blank question, with the fixed wording True/False and Assertion–Reason questions always use.</summary>
    public static QuestionInput Template(int? chapterId, QuestionType type)
    {
        var input = new QuestionInput { CategoryId = chapterId, Type = type };
        switch (type)
        {
            case QuestionType.TrueFalse:
                input.Options = [new() { Text = "True" }, new() { Text = "False" }];
                break;
            case QuestionType.AssertionReason:
                // The &nbsp; keeps the cursor outside the bold label, so typed text isn't bold.
                input.StemHtml = "<p><strong>Assertion (A):</strong>&nbsp;</p><p><strong>Reason (R):</strong>&nbsp;</p>";
                input.Options =
                [
                    new() { Text = "Both A and R are true, and R is the correct explanation of A." },
                    new() { Text = "Both A and R are true, but R is not the correct explanation of A." },
                    new() { Text = "A is true, but R is false." },
                    new() { Text = "A is false, but R is true." },
                ];
                break;
            default:
                break;
        }

        return input.WithOptionRows();
    }
}

public sealed class OptionInput
{
    [StringLength(QuestionOption.TextMaxLength)]
    public string? Text { get; set; }

    public bool IsCorrect { get; set; }
}

/// <summary>Display names and &lt;select&gt; options for the question enums.</summary>
public static class QuestionLabels
{
    public static string Of(QuestionType type) => type switch
    {
        QuestionType.SingleChoice => "Single choice",
        QuestionType.MultipleChoice => "Multiple correct",
        QuestionType.TrueFalse => "True / False",
        QuestionType.AssertionReason => "Assertion–Reason",
        _ => type.ToString(),
    };

    public static IReadOnlyList<SelectListItem> Types { get; } =
        [.. Enum.GetValues<QuestionType>().Select(t => new SelectListItem(Of(t), t.ToString()))];

    public static IReadOnlyList<SelectListItem> Difficulties { get; } =
        [.. Enum.GetValues<Difficulty>().Select(d => new SelectListItem(d.ToString(), d.ToString()))];
}

/// <summary>What the shared _QuestionFields partial needs from the Create and Edit pages.</summary>
public interface IQuestionForm
{
    QuestionInput Input { get; }

    IReadOnlyList<SelectListItem> ChapterItems { get; }
}