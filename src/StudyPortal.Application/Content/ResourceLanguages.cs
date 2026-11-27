namespace StudyPortal.Application.Content;

/// <param name="Code">BCP 47 tag stored on the resource and used for the page's lang attribute.</param>
public sealed record ResourceLanguage(string Code, string Name);

/// <summary>The languages a resource can be written in. One list for the admin form and the importer.</summary>
public static class ResourceLanguages
{
    public const string Default = "en";

    public static IReadOnlyList<ResourceLanguage> All { get; } =
    [
        new("en", "English"),
        new("hi", "Hindi"),
    ];

    public static bool IsSupported(string code) =>
        All.Any(language => language.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
}
