using TaskWave.Domain.Common;
using TaskWave.Domain.Enums;

namespace TaskWave.Domain.Audit;

public class AuditEntry : AuditableEntity
{
    public string EntityName { get; set; } = string.Empty;

    public Guid EntityId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string ChangesJson { get; set; } = "{}";

    public string CorrelationId { get; set; } = string.Empty;

    public string? TraceId { get; set; }

    public string? CausationId { get; set; }

    public Guid? ActorId { get; set; }
}

public class ActivityLog : AuditableEntity
{
    public Guid? OrganizationId { get; set; }

    public Guid? ActorId { get; set; }

    public string EntityName { get; set; } = string.Empty;

    public Guid EntityId { get; set; }

    public string Message { get; set; } = string.Empty;

    public string CorrelationId { get; set; } = string.Empty;

    public string? TraceId { get; set; }

    public string? CausationId { get; set; }
}

public class SecurityEvent : AuditableEntity
{
    public SecurityEventType EventType { get; set; }

    public Guid? UserId { get; set; }

    public string? Email { get; set; }

    public string? IpAddress { get; set; }

    public bool Succeeded { get; set; }

    public string? Details { get; set; }

    public string CorrelationId { get; set; } = string.Empty;

    public string? TraceId { get; set; }

    public string? CausationId { get; set; }
}
