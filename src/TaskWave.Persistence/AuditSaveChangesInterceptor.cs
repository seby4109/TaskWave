using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TaskWave.Application.Abstractions;
using TaskWave.Domain.Audit;
using TaskWave.Domain.Common;
using TaskWave.Domain.Identity;
using TaskWave.Domain.Notifications;
using TaskWave.Domain.Projects;
using TaskWave.Domain.WorkItems;

namespace TaskWave.Persistence;

public sealed class AuditSaveChangesInterceptor(IAuditContext audit) : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null)
        {
            WriteAudit(eventData.Context);
        }

        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            WriteAudit(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void WriteAudit(DbContext context)
    {
        var now = DateTimeOffset.UtcNow;
        var correlationId = string.IsNullOrWhiteSpace(audit.CorrelationId) ? Guid.CreateVersion7().ToString() : audit.CorrelationId;
        audit.CorrelationId = correlationId;
        var pending = new List<(EntityEntry Entry, string Action)>();

        foreach (var entry in context.ChangeTracker.Entries<AuditableEntity>().ToList())
        {
            if (IsTraceEntity(entry.Entity))
            {
                Stamp(entry, now);
                continue;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    Stamp(entry, now);
                    pending.Add((entry, "Created"));
                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = audit.UserId;
                    pending.Add((entry, "Updated"));
                    break;
                case EntityState.Deleted when entry.Entity is ISoftDelete soft:
                    entry.State = EntityState.Modified;
                    soft.IsDeleted = true;
                    soft.DeletedAt = now;
                    entry.Entity.UpdatedAt = now;
                    entry.Entity.UpdatedBy = audit.UserId;
                    pending.Add((entry, "Deleted"));
                    break;
                case EntityState.Deleted:
                    pending.Add((entry, "Deleted"));
                    break;
            }
        }

        foreach (var (entry, action) in pending)
        {
            var entity = (AuditableEntity)entry.Entity;
            context.Add(new AuditEntry
            {
                EntityName = entry.Metadata.ClrType.Name,
                EntityId = entity.Id,
                Action = action,
                ChangesJson = SerializeChanges(entry),
                CorrelationId = correlationId,
                TraceId = audit.TraceId,
                CausationId = audit.CausationId,
                ActorId = audit.UserId
            });

            if (entry.Entity is Project or WorkItem or Comment or Organization)
            {
                context.Add(new ActivityLog
                {
                    OrganizationId = OrganizationId(entry),
                    ActorId = audit.UserId,
                    EntityName = entry.Metadata.ClrType.Name,
                    EntityId = entity.Id,
                    Message = $"{action} {entry.Metadata.ClrType.Name}",
                    CorrelationId = correlationId,
                    TraceId = audit.TraceId,
                    CausationId = audit.CausationId
                });
            }
        }
    }

    private void Stamp(EntityEntry<AuditableEntity> entry, DateTimeOffset now)
    {
        if (entry.State != EntityState.Added)
        {
            return;
        }

        if (entry.Entity.Id == Guid.Empty)
        {
            entry.Entity.Id = Guid.CreateVersion7();
        }

        entry.Entity.CreatedAt = now;
        entry.Entity.UpdatedAt = now;
        entry.Entity.CreatedBy ??= audit.UserId;
        entry.Entity.UpdatedBy ??= audit.UserId;
    }

    private static bool IsTraceEntity(AuditableEntity entity) =>
        entity is AuditEntry or ActivityLog or SecurityEvent or CommunicationLog;

    private static Guid? OrganizationId(EntityEntry entry)
    {
        var property = entry.Properties.FirstOrDefault(item => item.Metadata.Name == "OrganizationId");
        return property?.CurrentValue as Guid?;
    }

    private static string SerializeChanges(EntityEntry entry)
    {
        var changes = new Dictionary<string, object?>();
        foreach (var property in entry.Properties)
        {
            if (property.Metadata.IsPrimaryKey())
            {
                continue;
            }

            if (entry.State == EntityState.Modified && !property.IsModified)
            {
                continue;
            }

            var name = property.Metadata.Name;
            if (name is "PasswordHash" or "TokenHash" or "PhoneNumberEncrypted")
            {
                changes[name] = "***";
                continue;
            }

            changes[name] = property.CurrentValue;
        }

        return JsonSerializer.Serialize(changes, JsonOptions);
    }
}
