using System.ComponentModel.DataAnnotations;

namespace AuditTrail;

public sealed class AuditLog
{
    internal bool StagedByInterceptor { get; init; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTimeOffset OccurredUtc { get; init; }
    [MaxLength(128)] public required string ActorId { get; init; }
    [MaxLength(512)] public required string EntityType { get; init; }
    public Guid EntityId { get; init; }
    [MaxLength(12)] public required string Action { get; init; }
    public required string ChangesJson { get; init; }
}
