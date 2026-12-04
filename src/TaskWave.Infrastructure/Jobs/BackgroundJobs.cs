using Hangfire;
using Microsoft.EntityFrameworkCore;
using TaskWave.Application.Abstractions;
using TaskWave.Domain.Audit;
using TaskWave.Domain.Enums;
using TaskWave.Domain.Identity;
using TaskWave.Persistence;

namespace TaskWave.Infrastructure.Jobs;

public sealed class HangfireJobScheduler(IBackgroundJobClient client) : IBackgroundJobScheduler
{
    public void EnqueueNotificationDispatch() => client.Enqueue<NotificationJob>(job => job.RunAsync());

    public void EnqueueAuditCleanup() => client.Enqueue<AuditCleanupJob>(job => job.RunAsync());

    public void EnqueueExpiredRefreshTokenCleanup() => client.Enqueue<ExpiredRefreshTokensCleanupJob>(job => job.RunAsync());
}

public sealed class NotificationJob(AppDbContext db, ICommunicationProvider communication, IAuditContext audit)
{
    public async Task RunAsync()
    {
        if (string.IsNullOrWhiteSpace(audit.CorrelationId))
        {
            audit.CorrelationId = Guid.CreateVersion7().ToString();
        }

        var pending = await db.Notifications
            .Where(notification => notification.Channel == NotificationChannel.Email && !notification.IsDelivered && !notification.IsDeleted)
            .OrderBy(notification => notification.CreatedAt)
            .Take(100)
            .ToListAsync();
        foreach (var notification in pending)
        {
            var user = await db.Users.FirstOrDefaultAsync(candidate => candidate.Id == notification.UserId);
            if (user is null)
            {
                notification.IsDelivered = true;
                continue;
            }

            await communication.SendAsync(new CommunicationMessage(
                NotificationChannel.Email,
                user.Email,
                notification.Title,
                notification.Body,
                notification.TemplateKey,
                user.Id), CancellationToken.None);
            notification.IsDelivered = true;
        }

        await db.SaveChangesAsync();
    }
}

public sealed class AuditCleanupJob(AppDbContext db, IAuditContext audit)
{
    public async Task RunAsync()
    {
        if (string.IsNullOrWhiteSpace(audit.CorrelationId))
        {
            audit.CorrelationId = Guid.CreateVersion7().ToString();
        }

        var cutoff = DateTimeOffset.UtcNow.AddDays(-365);
        var removedAudits = await db.AuditEntries.Where(entry => entry.CreatedAt < cutoff).ExecuteDeleteAsync();
        var removedActivity = await db.ActivityLogs.Where(entry => entry.CreatedAt < cutoff).ExecuteDeleteAsync();
        db.AuditEntries.Add(new AuditEntry
        {
            EntityName = nameof(AuditEntry),
            EntityId = Guid.Empty,
            Action = "Cleanup",
            ChangesJson = $"{{\"auditEntries\":{removedAudits},\"activityLogs\":{removedActivity}}}",
            CorrelationId = audit.CorrelationId,
            TraceId = audit.TraceId,
            CausationId = audit.CausationId
        });
        await db.SaveChangesAsync();
    }
}

public sealed class ExpiredRefreshTokensCleanupJob(AppDbContext db, IAuditContext audit)
{
    public async Task RunAsync()
    {
        if (string.IsNullOrWhiteSpace(audit.CorrelationId))
        {
            audit.CorrelationId = Guid.CreateVersion7().ToString();
        }

        var now = DateTimeOffset.UtcNow;
        var removed = await db.RefreshTokens.Where(token => token.ExpiresAt < now.AddDays(-7) || (token.RevokedAt != null && token.RevokedAt < now.AddDays(-1))).ExecuteDeleteAsync();
        db.AuditEntries.Add(new AuditEntry
        {
            EntityName = nameof(RefreshToken),
            EntityId = Guid.Empty,
            Action = "Cleanup",
            ChangesJson = $"{{\"removed\":{removed}}}",
            CorrelationId = audit.CorrelationId,
            TraceId = audit.TraceId,
            CausationId = audit.CausationId
        });
        await db.SaveChangesAsync();
    }
}
