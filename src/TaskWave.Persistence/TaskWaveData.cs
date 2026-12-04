using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TaskWave.Application.Abstractions;
using TaskWave.Domain.Audit;
using TaskWave.Domain.Identity;
using TaskWave.Domain.Notifications;
using TaskWave.Domain.Projects;
using TaskWave.Domain.WorkItems;
using TaskWave.Domain.Workflows;
using ProjectEnvironment = TaskWave.Domain.Projects.Environment;
using ProductVersion = TaskWave.Domain.Projects.Version;

namespace TaskWave.Persistence;

public sealed class EntitySet<T>(DbSet<T> set) : IEntitySet<T>
    where T : class
{
    public IQueryable<T> Query => set;

    public Task AddAsync(T entity, CancellationToken cancellationToken) => set.AddAsync(entity, cancellationToken).AsTask();

    public void Remove(T entity) => set.Remove(entity);
}

public sealed class TaskWaveData(AppDbContext db) : ITaskWaveData
{
    public IEntitySet<User> Users => new EntitySet<User>(db.Users);

    public IEntitySet<Organization> Organizations => new EntitySet<Organization>(db.Organizations);

    public IEntitySet<OrganizationUser> OrganizationUsers => new EntitySet<OrganizationUser>(db.OrganizationUsers);

    public IEntitySet<Role> Roles => new EntitySet<Role>(db.Roles);

    public IEntitySet<Permission> Permissions => new EntitySet<Permission>(db.Permissions);

    public IEntitySet<RolePermission> RolePermissions => new EntitySet<RolePermission>(db.RolePermissions);

    public IEntitySet<RefreshToken> RefreshTokens => new EntitySet<RefreshToken>(db.RefreshTokens);

    public IEntitySet<UserConsent> UserConsents => new EntitySet<UserConsent>(db.UserConsents);

    public IEntitySet<Project> Projects => new EntitySet<Project>(db.Projects);

    public IEntitySet<Team> Teams => new EntitySet<Team>(db.Teams);

    public IEntitySet<TeamMember> TeamMembers => new EntitySet<TeamMember>(db.TeamMembers);

    public IEntitySet<Component> Components => new EntitySet<Component>(db.Components);

    public IEntitySet<Label> Labels => new EntitySet<Label>(db.Labels);

    public IEntitySet<ProjectEnvironment> Environments => new EntitySet<ProjectEnvironment>(db.Environments);

    public IEntitySet<ProductVersion> Versions => new EntitySet<ProductVersion>(db.Versions);

    public IEntitySet<Release> Releases => new EntitySet<Release>(db.Releases);

    public IEntitySet<Milestone> Milestones => new EntitySet<Milestone>(db.Milestones);

    public IEntitySet<WorkItemType> WorkItemTypes => new EntitySet<WorkItemType>(db.WorkItemTypes);

    public IEntitySet<WorkItem> WorkItems => new EntitySet<WorkItem>(db.WorkItems);

    public IEntitySet<Comment> Comments => new EntitySet<Comment>(db.Comments);

    public IEntitySet<Attachment> Attachments => new EntitySet<Attachment>(db.Attachments);

    public IEntitySet<Watcher> Watchers => new EntitySet<Watcher>(db.Watchers);

    public IEntitySet<WorkItemDependency> WorkItemDependencies => new EntitySet<WorkItemDependency>(db.WorkItemDependencies);

    public IEntitySet<WorkItemLink> WorkItemLinks => new EntitySet<WorkItemLink>(db.WorkItemLinks);

    public IEntitySet<Workflow> Workflows => new EntitySet<Workflow>(db.Workflows);

    public IEntitySet<WorkflowStatus> WorkflowStatuses => new EntitySet<WorkflowStatus>(db.WorkflowStatuses);

    public IEntitySet<WorkflowTransition> WorkflowTransitions => new EntitySet<WorkflowTransition>(db.WorkflowTransitions);

    public IEntitySet<ProjectWorkflow> ProjectWorkflows => new EntitySet<ProjectWorkflow>(db.ProjectWorkflows);

    public IEntitySet<AuditEntry> AuditEntries => new EntitySet<AuditEntry>(db.AuditEntries);

    public IEntitySet<ActivityLog> ActivityLogs => new EntitySet<ActivityLog>(db.ActivityLogs);

    public IEntitySet<SecurityEvent> SecurityEvents => new EntitySet<SecurityEvent>(db.SecurityEvents);

    public IEntitySet<Notification> Notifications => new EntitySet<Notification>(db.Notifications);

    public IEntitySet<NotificationTemplate> NotificationTemplates => new EntitySet<NotificationTemplate>(db.NotificationTemplates);

    public IEntitySet<CommunicationLog> CommunicationLogs => new EntitySet<CommunicationLog>(db.CommunicationLogs);

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await action(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}

public sealed class WorkItemNumberAllocator(AppDbContext db) : IWorkItemNumberAllocator
{
    public async Task<int> AllocateAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = """
            UPDATE projects
            SET next_work_item_number = next_work_item_number + 1
            WHERE id = @id AND is_deleted = false
            RETURNING next_work_item_number - 1
            """;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "id";
        parameter.Value = projectId;
        command.Parameters.Add(parameter);
        var scalar = await command.ExecuteScalarAsync(cancellationToken);
        if (scalar is null or DBNull)
        {
            throw new Application.Common.NotFoundException("Project was not found.");
        }

        var tracked = db.ChangeTracker.Entries<Project>().FirstOrDefault(entry => entry.Entity.Id == projectId);
        if (tracked is not null)
        {
            await tracked.ReloadAsync(cancellationToken);
        }

        return Convert.ToInt32(scalar);
    }
}
