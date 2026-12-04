using TaskWave.Domain.Common;
using TaskWave.Domain.Enums;

namespace TaskWave.Domain.Notifications;

public class Notification : SoftDeletableEntity
{
    public Guid UserId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public NotificationChannel Channel { get; set; }

    public bool IsRead { get; set; }

    public bool IsDelivered { get; set; }

    public DateTimeOffset? ReadAt { get; set; }

    public string? TemplateKey { get; set; }

    public Guid? RelatedEntityId { get; set; }
}

public class NotificationTemplate : SoftDeletableEntity
{
    public string Key { get; set; } = string.Empty;

    public NotificationChannel Channel { get; set; }

    public string Subject { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;
}

public class CommunicationLog : AuditableEntity
{
    public NotificationChannel Channel { get; set; }

    public string Recipient { get; set; } = string.Empty;

    public string? TemplateKey { get; set; }

    public DeliveryStatus Status { get; set; }

    public string? Payload { get; set; }

    public string? Error { get; set; }

    public string CorrelationId { get; set; } = string.Empty;
}
