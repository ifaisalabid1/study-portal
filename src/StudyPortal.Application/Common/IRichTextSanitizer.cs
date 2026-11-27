namespace StudyPortal.Application.Common;

/// <summary>
/// Cleans HTML written in the admin editor before it is stored. Public pages render the stored
/// HTML with Html.Raw, so this is the XSS trust boundary: everything not explicitly allowed is removed.
/// </summary>
public interface IRichTextSanitizer
{
    /// <summary>Returns safe HTML, or null when nothing is left (blank input, an empty editor's "&lt;p&gt;&lt;/p&gt;").</summary>
    string? Sanitize(string? html);
}