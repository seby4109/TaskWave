using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TaskWave.Domain.Audit;
using TaskWave.Domain.Common;
using TaskWave.Domain.Identity;
using TaskWave.Domain.Notifications;
using TaskWave.Domain.Projects;
using TaskWave.Domain.WorkItems;
using TaskWave.Domain.Workflows;
using ProjectEnvironment = TaskWave.Domain.Projects.Environment;
using ProductVersion = TaskWave.Domain.Projects.Version;

namespace TaskWave.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<OrganizationUser> OrganizationUsers => Set<OrganizationUser>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<UserConsent> UserConsents => Set<UserConsent>();

    public DbSet<Project> Projects => Set<Project>();

    public DbSet<Team> Teams => Set<Team>();

    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();

    public DbSet<Component> Components => Set<Component>();

    public DbSet<Label> Labels => Set<Label>();

    public DbSet<ProjectEnvironment> Environments => Set<ProjectEnvironment>();

    public DbSet<ProductVersion> Versions => Set<ProductVersion>();

    public DbSet<Release> Releases => Set<Release>();

    public DbSet<Milestone> Milestones => Set<Milestone>();

    public DbSet<WorkItemType> WorkItemTypes => Set<WorkItemType>();

    public DbSet<WorkItem> WorkItems => Set<WorkItem>();

    public DbSet<Comment> Comments => Set<Comment>();

    public DbSet<Attachment> Attachments => Set<Attachment>();

    public DbSet<Watcher> Watchers => Set<Watcher>();

    public DbSet<WorkItemDependency> WorkItemDependencies => Set<WorkItemDependency>();

    public DbSet<WorkItemLink> WorkItemLinks => Set<WorkItemLink>();

    public DbSet<Workflow> Workflows => Set<Workflow>();

    public DbSet<WorkflowStatus> WorkflowStatuses => Set<WorkflowStatus>();

    public DbSet<WorkflowTransition> WorkflowTransitions => Set<WorkflowTransition>();

    public DbSet<ProjectWorkflow> ProjectWorkflows => Set<ProjectWorkflow>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();

    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();

    public DbSet<CommunicationLog> CommunicationLogs => Set<CommunicationLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(ISoftDelete).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            var method = typeof(AppDbContext).GetMethod(nameof(ApplySoftDeleteFilter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .MakeGenericMethod(entityType.ClrType);
            method.Invoke(null, [modelBuilder]);
        }

        SnakeCaseModel.Apply(modelBuilder);
        base.OnModelCreating(modelBuilder);
    }

    private static void ApplySoftDeleteFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, ISoftDelete
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(entity => !entity.IsDeleted);
    }
}

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = global::System.Environment.GetEnvironmentVariable("TASKWAVE_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=taskwave;Username=taskwave;Password=taskwave";
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new AppDbContext(options);
    }
}
