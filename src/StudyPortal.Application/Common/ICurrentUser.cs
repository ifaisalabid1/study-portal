namespace StudyPortal.Application.Common;

/// <summary>The signed-in staff member, if any. Null for anonymous requests, the CLI and background work.</summary>
public interface ICurrentUser
{
    string? UserId { get; }
}