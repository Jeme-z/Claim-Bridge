using ClaimBridge.Domain.Enums;

namespace ClaimBridge.Domain.Entities;

public sealed class AuditLog
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public string? UserEmail { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? OldValuesJson { get; set; }
    public string? NewValuesJson { get; set; }
    public string? IpAddress { get; set; }
    public string? CorrelationId { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}

public sealed class DocumentAccessLog
{
    public long Id { get; set; }
    public int DocumentId { get; set; }
    public int AccessedByUserId { get; set; }
    public DocumentAccessType AccessType { get; set; }
    public string? IpAddress { get; set; }
    public DateTime AccessedAt { get; set; } = DateTime.UtcNow;

    public ClaimDocument Document { get; set; } = null!;
}

public sealed class SystemSetting
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int? UpdatedByUserId { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
