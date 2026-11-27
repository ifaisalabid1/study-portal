using StudyPortal.Domain.Questions;

namespace StudyPortal.Application.Questions;

/// <summary>The fixed option wording True/False and Assertion–Reason questions use, for the admin form and the importer.</summary>
public static class StandardOptions
{
    public static IReadOnlyList<string> TrueFalse { get; } = ["True", "False"];

    public static IReadOnlyList<string> AssertionReason { get; } =
    [
        "Both A and R are true, and R is the correct explanation of A.",
        "Both A and R are true, but R is not the correct explanation of A.",
        "A is true, but R is false.",
        "A is false, but R is true.",
    ];

    /// <summary>The standard options of the type, or an empty list when it has none.</summary>
    public static IReadOnlyList<string> For(QuestionType type) => type switch
    {
        QuestionType.TrueFalse => TrueFalse,
        QuestionType.AssertionReason => AssertionReason,
        _ => [],
    };
}