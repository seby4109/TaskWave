using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TaskWave.Domain.Audit;
using TaskWave.Domain.Identity;
using TaskWave.Domain.Notifications;
using TaskWave.Domain.Projects;
using TaskWave.Domain.WorkItems;
using TaskWave.Domain.Workflows;
using ProjectEnvironment = TaskWave.Domain.Projects.Environment;
using ProductVersion = TaskWave.Domain.Projects.Version;

namespace TaskWave.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.Property(entity => entity.Email).HasMaxLength(320).IsRequired();
        builder.Property(entity => entity.NormalizedEmail).HasMaxLength(320).IsRequired();
        builder.Property(entity => entity.PasswordHash).HasMaxLength(512).IsRequired();
        builder.Property(entity => entity.DisplayName).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.PhoneNumberEncrypted).HasMaxLength(2048);
        builder.HasIndex(entity => entity.NormalizedEmail).IsUnique().HasFilter("is_deleted = false");
    }
}

public sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.ToTable("organizations");
        builder.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Slug).HasMaxLength(200).IsRequired();
        builder.HasIndex(entity => entity.Slug).IsUnique().HasFilter("is_deleted = false");
    }
}

public sealed class OrganizationUserConfiguration : IEntityTypeConfiguration<OrganizationUser>
{
    public void Configure(EntityTypeBuilder<OrganizationUser> builder)
    {
        builder.ToTable("organization_users");
        builder.HasIndex(entity => new { entity.OrganizationId, entity.UserId }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Organization).WithMany(entity => entity.Members).HasForeignKey(entity => entity.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.User).WithMany(entity => entity.Memberships).HasForeignKey(entity => entity.UserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Role).WithMany(entity => entity.Members).HasForeignKey(entity => entity.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("roles");
        builder.Property(entity => entity.Name).HasMaxLength(100).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(500);
        builder.HasIndex(entity => new { entity.OrganizationId, entity.Name }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Organization).WithMany(entity => entity.Roles).HasForeignKey(entity => entity.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("permissions");
        builder.Property(entity => entity.Key).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(400).IsRequired();
        builder.HasIndex(entity => entity.Key).IsUnique().HasFilter("is_deleted = false");
    }
}

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("role_permissions");
        builder.HasIndex(entity => new { entity.RoleId, entity.PermissionId }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Role).WithMany(entity => entity.RolePermissions).HasForeignKey(entity => entity.RoleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Permission).WithMany(entity => entity.RolePermissions).HasForeignKey(entity => entity.PermissionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("refresh_tokens");
        builder.Property(entity => entity.TokenHash).HasMaxLength(128).IsRequired();
        builder.Property(entity => entity.CreatedByIp).HasMaxLength(64);
        builder.HasIndex(entity => entity.TokenHash).IsUnique();
        builder.HasIndex(entity => entity.ExpiresAt);
        builder.HasOne(entity => entity.User).WithMany(entity => entity.RefreshTokens).HasForeignKey(entity => entity.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class UserConsentConfiguration : IEntityTypeConfiguration<UserConsent>
{
    public void Configure(EntityTypeBuilder<UserConsent> builder)
    {
        builder.ToTable("user_consents");
        builder.Property(entity => entity.ConsentType).HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.Version).HasMaxLength(40).IsRequired();
        builder.HasOne(entity => entity.User).WithMany(entity => entity.Consents).HasForeignKey(entity => entity.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ToTable("projects");
        builder.Property(entity => entity.Key).HasMaxLength(10).IsRequired();
        builder.Property(entity => entity.Name).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(8000);
        builder.HasIndex(entity => new { entity.OrganizationId, entity.Key }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Organization).WithMany(entity => entity.Projects).HasForeignKey(entity => entity.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.ToTable("teams");
        builder.Property(entity => entity.Name).HasMaxLength(160).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(2000);
        builder.HasOne(entity => entity.Project).WithMany(entity => entity.Teams).HasForeignKey(entity => entity.ProjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class TeamMemberConfiguration : IEntityTypeConfiguration<TeamMember>
{
    public void Configure(EntityTypeBuilder<TeamMember> builder)
    {
        builder.ToTable("team_members");
        builder.Property(entity => entity.RoleName).HasMaxLength(80).IsRequired();
        builder.HasIndex(entity => new { entity.TeamId, entity.UserId }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Team).WithMany(entity => entity.Members).HasForeignKey(entity => entity.TeamId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.User).WithMany().HasForeignKey(entity => entity.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ComponentConfiguration : IEntityTypeConfiguration<Component>
{
    public void Configure(EntityTypeBuilder<Component> builder)
    {
        builder.ToTable("components");
        builder.Property(entity => entity.Name).HasMaxLength(160).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(2000);
        builder.HasIndex(entity => new { entity.ProjectId, entity.Name }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Project).WithMany().HasForeignKey(entity => entity.ProjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LabelConfiguration : IEntityTypeConfiguration<Label>
{
    public void Configure(EntityTypeBuilder<Label> builder)
    {
        builder.ToTable("labels");
        builder.Property(entity => entity.Name).HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.Color).HasMaxLength(16).IsRequired();
        builder.HasIndex(entity => new { entity.ProjectId, entity.Name }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Project).WithMany().HasForeignKey(entity => entity.ProjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class EnvironmentConfiguration : IEntityTypeConfiguration<ProjectEnvironment>
{
    public void Configure(EntityTypeBuilder<ProjectEnvironment> builder)
    {
        builder.ToTable("environments");
        builder.Property(entity => entity.Name).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(2000);
        builder.HasIndex(entity => new { entity.ProjectId, entity.Name }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Project).WithMany().HasForeignKey(entity => entity.ProjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class VersionConfiguration : IEntityTypeConfiguration<ProductVersion>
{
    public void Configure(EntityTypeBuilder<ProductVersion> builder)
    {
        builder.ToTable("versions");
        builder.Property(entity => entity.Name).HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(2000);
        builder.HasIndex(entity => new { entity.ProjectId, entity.Name }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Project).WithMany().HasForeignKey(entity => entity.ProjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReleaseConfiguration : IEntityTypeConfiguration<Release>
{
    public void Configure(EntityTypeBuilder<Release> builder)
    {
        builder.ToTable("releases");
        builder.Property(entity => entity.Name).HasMaxLength(160).IsRequired();
        builder.Property(entity => entity.Notes).HasMaxLength(8000);
        builder.HasOne(entity => entity.Project).WithMany().HasForeignKey(entity => entity.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Version).WithMany().HasForeignKey(entity => entity.VersionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class MilestoneConfiguration : IEntityTypeConfiguration<Milestone>
{
    public void Configure(EntityTypeBuilder<Milestone> builder)
    {
        builder.ToTable("milestones");
        builder.Property(entity => entity.Name).HasMaxLength(160).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(4000);
        builder.HasOne(entity => entity.Project).WithMany().HasForeignKey(entity => entity.ProjectId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WorkItemTypeConfiguration : IEntityTypeConfiguration<WorkItemType>
{
    public void Configure(EntityTypeBuilder<WorkItemType> builder)
    {
        builder.ToTable("work_item_types");
        builder.Property(entity => entity.Name).HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.Kind).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(entity => new { entity.OrganizationId, entity.Kind }).IsUnique().HasFilter("is_deleted = false");
    }
}

public sealed class WorkItemConfiguration : IEntityTypeConfiguration<WorkItem>
{
    public void Configure(EntityTypeBuilder<WorkItem> builder)
    {
        builder.ToTable("work_items");
        builder.Property(entity => entity.Title).HasMaxLength(300).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(16000);
        builder.Property(entity => entity.Priority).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(entity => new { entity.ProjectId, entity.Number }).IsUnique().HasFilter("is_deleted = false");
        builder.HasIndex(entity => new { entity.ProjectId, entity.StatusId });
        builder.HasOne(entity => entity.Project).WithMany(entity => entity.WorkItems).HasForeignKey(entity => entity.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Type).WithMany().HasForeignKey(entity => entity.TypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Status).WithMany().HasForeignKey(entity => entity.StatusId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Assignee).WithMany().HasForeignKey(entity => entity.AssigneeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Reporter).WithMany().HasForeignKey(entity => entity.ReporterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Parent).WithMany().HasForeignKey(entity => entity.ParentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Milestone).WithMany().HasForeignKey(entity => entity.MilestoneId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("comments");
        builder.Property(entity => entity.Body).HasMaxLength(16000).IsRequired();
        builder.HasIndex(entity => entity.WorkItemId);
        builder.HasOne(entity => entity.WorkItem).WithMany(entity => entity.Comments).HasForeignKey(entity => entity.WorkItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Author).WithMany().HasForeignKey(entity => entity.AuthorId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> builder)
    {
        builder.ToTable("attachments");
        builder.Property(entity => entity.FileName).HasMaxLength(260).IsRequired();
        builder.Property(entity => entity.ContentType).HasMaxLength(160).IsRequired();
        builder.Property(entity => entity.Bucket).HasMaxLength(128).IsRequired();
        builder.Property(entity => entity.ObjectKey).HasMaxLength(512).IsRequired();
        builder.HasIndex(entity => entity.ObjectKey).IsUnique();
        builder.HasOne(entity => entity.WorkItem).WithMany(entity => entity.Attachments).HasForeignKey(entity => entity.WorkItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WatcherConfiguration : IEntityTypeConfiguration<Watcher>
{
    public void Configure(EntityTypeBuilder<Watcher> builder)
    {
        builder.ToTable("watchers");
        builder.HasIndex(entity => new { entity.WorkItemId, entity.UserId }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.WorkItem).WithMany(entity => entity.Watchers).HasForeignKey(entity => entity.WorkItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.User).WithMany().HasForeignKey(entity => entity.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WorkItemDependencyConfiguration : IEntityTypeConfiguration<WorkItemDependency>
{
    public void Configure(EntityTypeBuilder<WorkItemDependency> builder)
    {
        builder.ToTable("work_item_dependencies");
        builder.Property(entity => entity.Kind).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(entity => new { entity.WorkItemId, entity.DependsOnWorkItemId }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.WorkItem).WithMany().HasForeignKey(entity => entity.WorkItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.DependsOn).WithMany().HasForeignKey(entity => entity.DependsOnWorkItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WorkItemLinkConfiguration : IEntityTypeConfiguration<WorkItemLink>
{
    public void Configure(EntityTypeBuilder<WorkItemLink> builder)
    {
        builder.ToTable("work_item_links");
        builder.Property(entity => entity.LinkType).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(entity => new { entity.SourceWorkItemId, entity.TargetWorkItemId, entity.LinkType }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Source).WithMany().HasForeignKey(entity => entity.SourceWorkItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Target).WithMany().HasForeignKey(entity => entity.TargetWorkItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WorkflowConfiguration : IEntityTypeConfiguration<Workflow>
{
    public void Configure(EntityTypeBuilder<Workflow> builder)
    {
        builder.ToTable("workflows");
        builder.Property(entity => entity.Name).HasMaxLength(160).IsRequired();
        builder.Property(entity => entity.Description).HasMaxLength(2000);
    }
}

public sealed class WorkflowStatusConfiguration : IEntityTypeConfiguration<WorkflowStatus>
{
    public void Configure(EntityTypeBuilder<WorkflowStatus> builder)
    {
        builder.ToTable("workflow_statuses");
        builder.Property(entity => entity.Name).HasMaxLength(80).IsRequired();
        builder.Property(entity => entity.Category).HasConversion<string>().HasMaxLength(32);
        builder.HasIndex(entity => new { entity.WorkflowId, entity.Name }).IsUnique().HasFilter("is_deleted = false");
        builder.HasOne(entity => entity.Workflow).WithMany(entity => entity.Statuses).HasForeignKey(entity => entity.WorkflowId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class WorkflowTransitionConfiguration : IEntityTypeConfiguration<WorkflowTransition>
{
    public void Configure(EntityTypeBuilder<WorkflowTransition> builder)
    {
        builder.ToTable("workflow_transitions");
        builder.Property(entity => entity.Name).HasMaxLength(160).IsRequired();
        builder.HasOne(entity => entity.Workflow).WithMany(entity => entity.Transitions).HasForeignKey(entity => entity.WorkflowId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.FromStatus).WithMany().HasForeignKey(entity => entity.FromStatusId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.ToStatus).WithMany().HasForeignKey(entity => entity.ToStatusId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ProjectWorkflowConfiguration : IEntityTypeConfiguration<ProjectWorkflow>
{
    public void Configure(EntityTypeBuilder<ProjectWorkflow> builder)
    {
        builder.ToTable("project_workflows");
        builder.HasIndex(entity => entity.ProjectId).IsUnique().HasFilter("is_deleted = false AND is_default = true");
        builder.HasOne(entity => entity.Project).WithMany(entity => entity.Workflows).HasForeignKey(entity => entity.ProjectId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(entity => entity.Workflow).WithMany(entity => entity.Projects).HasForeignKey(entity => entity.WorkflowId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_entries");
        builder.Property(entity => entity.EntityName).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.Action).HasMaxLength(40).IsRequired();
        builder.Property(entity => entity.ChangesJson).HasColumnType("jsonb").IsRequired();
        builder.Property(entity => entity.CorrelationId).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.TraceId).HasMaxLength(64);
        builder.Property(entity => entity.CausationId).HasMaxLength(64);
        builder.HasIndex(entity => entity.CreatedAt);
        builder.HasIndex(entity => entity.CorrelationId);
        builder.HasIndex(entity => new { entity.EntityName, entity.EntityId });
    }
}

public sealed class ActivityLogConfiguration : IEntityTypeConfiguration<ActivityLog>
{
    public void Configure(EntityTypeBuilder<ActivityLog> builder)
    {
        builder.ToTable("activity_logs");
        builder.Property(entity => entity.EntityName).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.Message).HasMaxLength(500).IsRequired();
        builder.Property(entity => entity.CorrelationId).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.TraceId).HasMaxLength(64);
        builder.Property(entity => entity.CausationId).HasMaxLength(64);
        builder.HasIndex(entity => entity.CreatedAt);
    }
}

public sealed class SecurityEventConfiguration : IEntityTypeConfiguration<SecurityEvent>
{
    public void Configure(EntityTypeBuilder<SecurityEvent> builder)
    {
        builder.ToTable("security_events");
        builder.Property(entity => entity.EventType).HasConversion<string>().HasMaxLength(40);
        builder.Property(entity => entity.Email).HasMaxLength(320);
        builder.Property(entity => entity.IpAddress).HasMaxLength(64);
        builder.Property(entity => entity.Details).HasMaxLength(2000);
        builder.Property(entity => entity.CorrelationId).HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.TraceId).HasMaxLength(64);
        builder.Property(entity => entity.CausationId).HasMaxLength(64);
        builder.HasIndex(entity => new { entity.Email, entity.CreatedAt });
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.Property(entity => entity.Title).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Body).HasMaxLength(4000).IsRequired();
        builder.Property(entity => entity.Channel).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.TemplateKey).HasMaxLength(120);
        builder.HasIndex(entity => new { entity.UserId, entity.IsRead });
        builder.HasIndex(entity => new { entity.Channel, entity.IsDelivered });
    }
}

public sealed class NotificationTemplateConfiguration : IEntityTypeConfiguration<NotificationTemplate>
{
    public void Configure(EntityTypeBuilder<NotificationTemplate> builder)
    {
        builder.ToTable("notification_templates");
        builder.Property(entity => entity.Key).HasMaxLength(120).IsRequired();
        builder.Property(entity => entity.Channel).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.Subject).HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.Body).HasMaxLength(8000).IsRequired();
        builder.HasIndex(entity => new { entity.Key, entity.Channel }).IsUnique().HasFilter("is_deleted = false");
    }
}

public sealed class CommunicationLogConfiguration : IEntityTypeConfiguration<CommunicationLog>
{
    public void Configure(EntityTypeBuilder<CommunicationLog> builder)
    {
        builder.ToTable("communication_logs");
        builder.Property(entity => entity.Channel).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.Recipient).HasMaxLength(320).IsRequired();
        builder.Property(entity => entity.TemplateKey).HasMaxLength(120);
        builder.Property(entity => entity.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(entity => entity.Payload).HasMaxLength(8000);
        builder.Property(entity => entity.Error).HasMaxLength(2000);
        builder.Property(entity => entity.CorrelationId).HasMaxLength(64).IsRequired();
        builder.HasIndex(entity => entity.CreatedAt);
    }
}
