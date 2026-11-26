using StudyPortal.Domain.Common;

namespace StudyPortal.Domain.Auditing;

public enum AuditAction
{
    Created = 0,
    Updated = 1,
    Deleted = 2,
}

/// <summary>Who changed what and when. Written automatically by a SaveChanges interceptor.</summary>
public sealed class AuditLog : Entity
{
    public const int UserIdMaxLength = 64;
    public const int EntityTypeMaxLength = 100;
    public const int EntityIdMaxLength = 64;

    public string? UserId { get; private set; }
    public string EntityType { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public AuditAction Action { get; private set; }
    public DateTime OccurredAt { get; private set; }

    /// <summary>JSON: { "Title": { "old": "…", "new": "…" } }.</summary>
    public string? ChangesJson { get; private set; }

    private AuditLog() { } // EF Core

    public static AuditLog Record(
        string? userId, string entityType, string entityId, AuditAction action, DateTime utcNow, string? changesJson) =>
        new()
        {
            UserId = Guard.Optional(userId, UserIdMaxLength),
            EntityType = Guard.Required(entityType, EntityTypeMaxLength),
            EntityId = Guard.Required(entityId, EntityIdMaxLength),
            Action = action,
            OccurredAt = utcNow,
            ChangesJson = changesJson,
        };
}
