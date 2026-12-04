using TaskWave.Domain.Audit;
using TaskWave.Domain.Identity;
using TaskWave.Domain.Notifications;
using TaskWave.Domain.Projects;
using TaskWave.Domain.WorkItems;
using TaskWave.Domain.Workflows;
using ProjectEnvironment = TaskWave.Domain.Projects.Environment;
using ProductVersion = TaskWave.Domain.Projects.Version;

namespace TaskWave.Application.Abstractions;

public interface IEntitySet<T>
    where T : class
{
    IQueryable<T> Query { get; }

    Task AddAsync(T entity, CancellationToken cancellationToken);

    void Remove(T entity);
}

public interface ITaskWaveData
{
    IEntitySet<User> Users { get; }

    IEntitySet<Organization> Organizations { get; }

    IEntitySet<OrganizationUser> OrganizationUsers { get; }

    IEntitySet<Role> Roles { get; }

    IEntitySet<Permission> Permissions { get; }

    IEntitySet<RolePermission> RolePermissions { get; }

    IEntitySet<RefreshToken> RefreshTokens { get; }

    IEntitySet<UserConsent> UserConsents { get; }

    IEntitySet<Project> Projects { get; }

    IEntitySet<Team> Teams { get; }

    IEntitySet<TeamMember> TeamMembers { get; }

    IEntitySet<Component> Components { get; }

    IEntitySet<Label> Labels { get; }

    IEntitySet<ProjectEnvironment> Environments { get; }

    IEntitySet<ProductVersion> Versions { get; }

    IEntitySet<Release> Releases { get; }

    IEntitySet<Milestone> Milestones { get; }

    IEntitySet<WorkItemType> WorkItemTypes { get; }

    IEntitySet<WorkItem> WorkItems { get; }

    IEntitySet<Comment> Comments { get; }

    IEntitySet<Attachment> Attachments { get; }

    IEntitySet<Watcher> Watchers { get; }

    IEntitySet<WorkItemDependency> WorkItemDependencies { get; }

    IEntitySet<WorkItemLink> WorkItemLinks { get; }

    IEntitySet<Workflow> Workflows { get; }

    IEntitySet<WorkflowStatus> WorkflowStatuses { get; }

    IEntitySet<WorkflowTransition> WorkflowTransitions { get; }

    IEntitySet<ProjectWorkflow> ProjectWorkflows { get; }

    IEntitySet<AuditEntry> AuditEntries { get; }

    IEntitySet<ActivityLog> ActivityLogs { get; }

    IEntitySet<SecurityEvent> SecurityEvents { get; }

    IEntitySet<Notification> Notifications { get; }

    IEntitySet<NotificationTemplate> NotificationTemplates { get; }

    IEntitySet<CommunicationLog> CommunicationLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken);
}

public interface IWorkItemNumberAllocator
{
    Task<int> AllocateAsync(Guid projectId, CancellationToken cancellationToken);
}

public interface IAuditContext
{
    Guid? UserId { get; set; }

    string CorrelationId { get; set; }

    string? TraceId { get; set; }

    string? CausationId { get; set; }
}

public sealed class RequestAuditContext : IAuditContext
{
    public Guid? UserId { get; set; }

    public string CorrelationId { get; set; } = string.Empty;

    public string? TraceId { get; set; }

    public string? CausationId { get; set; }
}

public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid? UserId { get; }

    Guid? OrganizationId { get; }

    string? Email { get; }

    IReadOnlyCollection<string> Permissions { get; }
}

public interface IRequestMetadata
{
    string? IpAddress { get; }

    string? UserAgent { get; }
}
