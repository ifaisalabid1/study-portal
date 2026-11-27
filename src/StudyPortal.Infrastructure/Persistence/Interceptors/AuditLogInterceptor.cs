using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

using StudyPortal.Application.Common;
using StudyPortal.Domain.Auditing;
using StudyPortal.Domain.Common;

namespace StudyPortal.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Writes one <see cref="AuditLog"/> row per created, updated or deleted domain entity.
/// <para>
/// New rows only get their Id after the INSERT, so changes are captured before saving and the audit rows are
/// written by a second save straight after. Both run in one transaction (ours, unless the caller already
/// opened one), so data and audit trail are committed or rolled back together.
/// </para>
/// Identity tables are not domain entities and are skipped, and so is the audit table itself.
/// </summary>
internal sealed class AuditLogInterceptor(ICurrentUser currentUser, TimeProvider timeProvider) : SaveChangesInterceptor
{
    private const int MaxValueLength = 1000; // keeps big HTML bodies from doubling the database

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly HashSet<string> IgnoredProperties =
        [nameof(Entity.Id), nameof(AuditableEntity.CreatedAt), nameof(AuditableEntity.UpdatedAt)];

    // Per-context state between SavingChanges and SavedChanges; the interceptor itself is a singleton.
    private readonly ConditionalWeakTable<DbContext, PendingAudit> _pending = [];

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (Capture(eventData.Context) is { } pending && pending.Context.Database.CurrentTransaction is null)
        {
            pending.OwnedTransaction = pending.Context.Database.BeginTransaction();
        }

        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (Capture(eventData.Context) is { } pending && pending.Context.Database.CurrentTransaction is null)
        {
            pending.OwnedTransaction = await pending.Context.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        }

        return result;
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        if (TakePending(eventData.Context) is { } pending)
        {
            using (pending.OwnedTransaction)
            {
                pending.Context.Set<AuditLog>().AddRange(pending.ToLogs());
                pending.Context.SaveChanges();
                pending.OwnedTransaction?.Commit();
            }
        }

        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (TakePending(eventData.Context) is { } pending)
        {
            await using (pending.OwnedTransaction)
            {
                pending.Context.Set<AuditLog>().AddRange(pending.ToLogs());
                await pending.Context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                if (pending.OwnedTransaction is not null)
                {
                    await pending.OwnedTransaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                }
            }
        }

        return result;
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) =>
        TakePending(eventData.Context)?.OwnedTransaction?.Dispose(); // disposing without commit = rollback

    public override async Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        if (TakePending(eventData.Context)?.OwnedTransaction is { } transaction)
        {
            await transaction.DisposeAsync().ConfigureAwait(false);
        }
    }

    private PendingAudit? Capture(DbContext? context)
    {
        // The second (audit-only) save finds nothing to capture, so this never recurses.
        if (context is null || _pending.TryGetValue(context, out _))
        {
            return null;
        }

        var changes = new List<PendingChange>();
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is not Entity || entry.Entity is AuditLog)
            {
                continue;
            }

            var change = entry.State switch
            {
                EntityState.Added => new PendingChange(entry, AuditAction.Created, Describe(entry, includeOld: false, includeNew: true)),
                EntityState.Deleted => new PendingChange(entry, AuditAction.Deleted, Describe(entry, includeOld: true, includeNew: false)),
                EntityState.Modified => Describe(entry, includeOld: true, includeNew: true) is { } json
                    ? new PendingChange(entry, AuditAction.Updated, json)
                    : null, // only timestamps changed: nothing worth logging
                _ => null,
            };

            if (change is not null)
            {
                changes.Add(change);
            }
        }

        if (changes.Count == 0)
        {
            return null;
        }

        var pending = new PendingAudit(context, changes, currentUser.UserId, timeProvider.GetUtcNow().UtcDateTime);
        _pending.Add(context, pending);
        return pending;
    }

    private PendingAudit? TakePending(DbContext? context)
    {
        if (context is null || !_pending.TryGetValue(context, out var pending))
        {
            return null;
        }

        _pending.Remove(context);
        return pending;
    }

    /// <summary>{ "Title": { "old": "…", "new": "…" } } for the properties that matter. Null if none changed.</summary>
    private static string? Describe(EntityEntry entry, bool includeOld, bool includeNew)
    {
        var diff = new Dictionary<string, Dictionary<string, object?>>();

        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name;
            if (IgnoredProperties.Contains(name))
            {
                continue;
            }

            var oldValue = includeOld ? ToStoreValue(property, property.OriginalValue) : null;
            var newValue = includeNew ? ToStoreValue(property, property.CurrentValue) : null;

            if (entry.State == EntityState.Modified && (!property.IsModified || Equals(oldValue, newValue)))
            {
                continue;
            }

            if (entry.State == EntityState.Added && newValue is null)
            {
                continue;
            }

            var values = new Dictionary<string, object?>();
            if (includeOld)
            {
                values["old"] = oldValue;
            }

            if (includeNew)
            {
                values["new"] = newValue;
            }

            diff[name] = values;
        }

        return diff.Count == 0 ? null : JsonSerializer.Serialize(diff, JsonOptions);
    }

    /// <summary>Value as stored in the database (Slug → its string), with long text truncated. Enums stay names.</summary>
    private static object? ToStoreValue(PropertyEntry property, object? value)
    {
        if (value is not null and not Enum && property.Metadata.GetTypeMapping().Converter is { } converter)
        {
            value = converter.ConvertToProvider(value);
        }

        return value is string { Length: > MaxValueLength } text ? string.Concat(text.AsSpan(0, MaxValueLength), "…") : value;
    }

    private sealed record PendingChange(EntityEntry Entry, AuditAction Action, string? ChangesJson)
    {
        // Deleted rows keep their key; added rows have their database-generated key by the time this is read.
        public string EntityId => string.Join(',', Entry.Metadata.FindPrimaryKey()!.Properties.Select(p => Entry.Property(p.Name).CurrentValue));
    }

    private sealed class PendingAudit(DbContext context, List<PendingChange> changes, string? userId, DateTime occurredAt)
    {
        public DbContext Context { get; } = context;
        public IDbContextTransaction? OwnedTransaction { get; set; }

        public IEnumerable<AuditLog> ToLogs() => changes.Select(c => AuditLog.Record(
            userId, c.Entry.Metadata.ClrType.Name, c.EntityId, c.Action, occurredAt, c.ChangesJson));
    }
}