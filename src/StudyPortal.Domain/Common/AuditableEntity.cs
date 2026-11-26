namespace StudyPortal.Domain.Common;

/// <summary>
/// CreatedAt/UpdatedAt are set by a SaveChanges interceptor in Infrastructure.
/// Always UTC — SQLite cannot order or compare DateTimeOffset in SQL.
/// </summary>
public abstract class AuditableEntity : Entity
{
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
}