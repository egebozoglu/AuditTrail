using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AuditTrail;

/// <summary>Stages audit rows in the same EF Core save as the business changes.</summary>
public sealed class AuditInterceptor(Func<string> getActorId) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (!result.HasResult && eventData.Context is { } db)
            StageChanges(db);

        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(SavingChanges(eventData, result));
    }

    private void StageChanges(DbContext db)
    {
        // A failed SaveChanges can leave these rows pending. Rebuild on retry.
        foreach (var pending in db.ChangeTracker.Entries<AuditLog>()
                     .Where(e => e.State == EntityState.Added && e.Entity.StagedByInterceptor).ToArray())
            pending.State = EntityState.Detached;

        var entries = db.ChangeTracker.Entries()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .Where(e => e.Metadata.ClrType.IsDefined(typeof(AuditableAttribute)))
            .ToArray();

        if (entries.Length == 0) return;

        var actor = getActorId();
        ArgumentException.ThrowIfNullOrWhiteSpace(actor);
        var now = DateTimeOffset.UtcNow;
        var logs = new List<AuditLog>();

        foreach (var entry in entries)
        {
            var key = GetKey(entry);
            var changes = GetChanges(entry, key);
            if (entry.State == EntityState.Modified && changes.Count == 0) continue;

            logs.Add(new AuditLog
            {
                StagedByInterceptor = true,
                OccurredUtc = now,
                ActorId = actor,
                EntityType = entry.Metadata.Name,
                EntityId = (Guid)key.CurrentValue!,
                Action = entry.State switch
                {
                    EntityState.Added => "Insert",
                    EntityState.Modified => "Update",
                    _ => "Delete"
                },
                ChangesJson = JsonSerializer.Serialize(changes)
            });
        }

        // No nested SaveChanges call or independent transaction.
        db.Set<AuditLog>().AddRange(logs);
    }

    private static PropertyEntry GetKey(EntityEntry entry)
    {
        var key = entry.Metadata.FindPrimaryKey();
        if (key is null || key.Properties.Count != 1)
            throw new InvalidOperationException("Auditing requires a single Guid key.");

        var id = entry.Property(key.Properties[0].Name);
        var member = id.Metadata.PropertyInfo;
        if (id.IsTemporary || id.CurrentValue is not Guid value || value == Guid.Empty ||
            member is null || !member.IsDefined(typeof(AuditIncludeAttribute)) ||
            member.IsDefined(typeof(AuditRedactAttribute)))
            throw new InvalidOperationException(
                $"{entry.Metadata.Name} needs a permanent, non-empty Guid key marked [AuditInclude].");

        return id;
    }

    private static Dictionary<string, object> GetChanges(EntityEntry entry, PropertyEntry key)
    {
        var changes = new Dictionary<string, object>();
        foreach (var field in entry.Properties)
        {
            if (field.Metadata == key.Metadata || field.Metadata.PropertyInfo is not { } member)
                continue;
            if (entry.State == EntityState.Modified && !field.IsModified) continue;

            var include = member.IsDefined(typeof(AuditIncludeAttribute));
            var redact = member.IsDefined(typeof(AuditRedactAttribute));
            if (include && redact)
                throw new InvalidOperationException($"Conflicting audit rules on {member.Name}.");

            // Never pass a redacted value into the JSON serializer.
            if (redact)
                changes[member.Name] = new { Redacted = true };
            else if (include)
                changes[member.Name] = new
                {
                    Old = entry.State == EntityState.Added ? null : field.OriginalValue,
                    New = entry.State == EntityState.Deleted ? null : field.CurrentValue
                };
        }
        return changes;
    }
}
