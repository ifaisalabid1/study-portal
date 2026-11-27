namespace StudyPortal.Domain.Taxonomy;

public enum CategoryKind
{
    Board = 0,   // CBSE, ICSE, state boards
    Exam = 1,    // JEE, NEET, CUET
    Class = 2,   // Class 6 … Class 12
    Subject = 3,
    Chapter = 4,
}

public static class CategoryKindRules
{
    /// <summary>Which kind of parent each kind may have. Null means "root".</summary>
    public static bool IsValidParent(CategoryKind child, CategoryKind? parent) => child switch
    {
        CategoryKind.Board or CategoryKind.Exam => parent is null,
        CategoryKind.Class => parent is CategoryKind.Board,
        CategoryKind.Subject => parent is CategoryKind.Class or CategoryKind.Exam,
        CategoryKind.Chapter => parent is CategoryKind.Subject,
        _ => false,
    };

    /// <summary>The kinds that may be created under <paramref name="parent"/> (null = the root), for the admin UI.</summary>
    public static IReadOnlyList<CategoryKind> AllowedChildKinds(CategoryKind? parent) =>
        [.. Enum.GetValues<CategoryKind>().Where(kind => IsValidParent(kind, parent))];
}