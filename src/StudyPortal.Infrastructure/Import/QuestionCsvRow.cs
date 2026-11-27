using CsvHelper;

namespace StudyPortal.Infrastructure.Import;

/// <summary>One CSV line of the question import, as text (see <see cref="ResourceCsvRow"/> for why).</summary>
[CsvRecord]
internal sealed partial class QuestionCsvRow
{
    /// <summary>Chapter path, e.g. "cbse/class-10/science/light".</summary>
    [CsvColumn("chapter")]
    public string Chapter { get; set; } = string.Empty;

    /// <summary>The question: HTML, or plain text where a blank line starts a new paragraph.</summary>
    [CsvColumn("question")]
    public string Question { get; set; } = string.Empty;

    /// <summary>single (default), multiple, true-false or assertion-reason.</summary>
    [CsvColumn("type", Optional = true)]
    public string? Type { get; set; }

    [CsvColumn("a", Optional = true)]
    public string? A { get; set; }

    [CsvColumn("b", Optional = true)]
    public string? B { get; set; }

    [CsvColumn("c", Optional = true)]
    public string? C { get; set; }

    [CsvColumn("d", Optional = true)]
    public string? D { get; set; }

    [CsvColumn("e", Optional = true)]
    public string? E { get; set; }

    [CsvColumn("f", Optional = true)]
    public string? F { get; set; }

    /// <summary>The correct option letter(s): "B", or "A,C" for a multiple-correct question.</summary>
    [CsvColumn("answer")]
    public string Answer { get; set; } = string.Empty;

    [CsvColumn("explanation", Optional = true)]
    public string? Explanation { get; set; }

    /// <summary>easy, medium (default) or hard.</summary>
    [CsvColumn("difficulty", Optional = true)]
    public string? Difficulty { get; set; }

    [CsvColumn("source", Optional = true)]
    public string? Source { get; set; }

    /// <summary>draft (default) or published.</summary>
    [CsvColumn("status", Optional = true)]
    public string? Status { get; set; }

    /// <summary>The option cells, in column order a–f.</summary>
    public string?[] Options() => [A, B, C, D, E, F];

    public bool IsBlank() =>
        string.IsNullOrWhiteSpace(Chapter) && string.IsNullOrWhiteSpace(Question) && string.IsNullOrWhiteSpace(Answer)
        && Options().All(string.IsNullOrWhiteSpace) && string.IsNullOrWhiteSpace(Type)
        && string.IsNullOrWhiteSpace(Explanation) && string.IsNullOrWhiteSpace(Difficulty)
        && string.IsNullOrWhiteSpace(Source) && string.IsNullOrWhiteSpace(Status);
}