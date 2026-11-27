using StudyPortal.Domain.Common;

namespace StudyPortal.Domain.Seo;

public enum RedirectKind
{
    Permanent = 301,
    Temporary = 302,
    Gone = 410, // content removed on purpose: tells Google to drop it faster than a 404
}

/// <summary>Keeps old URLs working (and their ranking) after a slug change or removal.</summary>
public sealed class Redirect : AuditableEntity
{
    public const int PathMaxLength = 600;

    public string FromPath { get; private set; } = string.Empty;
    public string? ToPath { get; private set; }
    public RedirectKind Kind { get; private set; }

    private Redirect() { } // EF Core

    public static Redirect To(string fromPath, string toPath, RedirectKind kind = RedirectKind.Permanent)
    {
        if (kind == RedirectKind.Gone)
        {
            throw new ArgumentException("Use Redirect.Gone for removed content.", nameof(kind));
        }

        var redirect = new Redirect { FromPath = NormalizePath(fromPath), Kind = kind };
        redirect.Retarget(toPath);
        return redirect;
    }

    public static Redirect Gone(string fromPath) =>
        new() { FromPath = NormalizePath(fromPath), Kind = RedirectKind.Gone };

    /// <summary>Points the redirect somewhere else, e.g. to collapse A→B→C into A→C.</summary>
    public void Retarget(string toPath)
    {
        var normalized = NormalizePath(toPath);
        if (normalized == FromPath)
        {
            throw new DomainException("A redirect cannot point to itself.");
        }

        ToPath = normalized;
        if (Kind == RedirectKind.Gone)
        {
            Kind = RedirectKind.Permanent;
        }
    }

    /// <summary>The content behind <see cref="FromPath"/> was removed on purpose: answer 410.</summary>
    public void MarkGone()
    {
        ToPath = null;
        Kind = RedirectKind.Gone;
    }

    /// <summary>"Class-10/Science/" → "/class-10/science". Same canonical form the router uses.</summary>
    public static string NormalizePath(string path)
    {
        var trimmed = Guard.Required(path, PathMaxLength).ToLowerInvariant().Trim('/');
        return "/" + trimmed;
    }
}
