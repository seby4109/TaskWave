using TaskWave.Domain.Common;
using TaskWave.Domain.Enums;
using TaskWave.Domain.Identity;
using TaskWave.Domain.Projects;
using TaskWave.Domain.Workflows;

namespace TaskWave.Domain.WorkItems;

public class WorkItemType : SoftDeletableEntity
{
    public Guid OrganizationId { get; set; }

    public string Name { get; set; } = string.Empty;

    public WorkItemKind Kind { get; set; }

    public bool IsSystem { get; set; }
}

public class WorkItem : SoftDeletableEntity
{
    public Guid ProjectId { get; set; }

    public Guid TypeId { get; set; }

    public Guid StatusId { get; set; }

    public int Number { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public WorkItemPriority Priority { get; set; } = WorkItemPriority.Medium;

    public Guid? AssigneeId { get; set; }

    public Guid ReporterId { get; set; }

    public Guid? ParentId { get; set; }

    public Guid? MilestoneId { get; set; }

    public int? StoryPoints { get; set; }

    public Project? Project { get; set; }

    public WorkItemType? Type { get; set; }

    public WorkflowStatus? Status { get; set; }

    public User? Assignee { get; set; }

    public User? Reporter { get; set; }

    public WorkItem? Parent { get; set; }

    public Milestone? Milestone { get; set; }

    public ICollection<Comment> Comments { get; set; } = new List<Comment>();

    public ICollection<Attachment> Attachments { get; set; } = new List<Attachment>();

    public ICollection<Watcher> Watchers { get; set; } = new List<Watcher>();
}

public class Comment : SoftDeletableEntity
{
    public Guid WorkItemId { get; set; }

    public Guid AuthorId { get; set; }

    public string Body { get; set; } = string.Empty;

    public WorkItem? WorkItem { get; set; }

    public User? Author { get; set; }
}

public class Attachment : SoftDeletableEntity
{
    public Guid WorkItemId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public string ContentType { get; set; } = "application/octet-stream";

    public long SizeBytes { get; set; }

    public string Bucket { get; set; } = string.Empty;

    public string ObjectKey { get; set; } = string.Empty;

    public Guid UploadedBy { get; set; }

    public WorkItem? WorkItem { get; set; }
}

public class Watcher : SoftDeletableEntity
{
    public Guid WorkItemId { get; set; }

    public Guid UserId { get; set; }

    public WorkItem? WorkItem { get; set; }

    public User? User { get; set; }
}

public class WorkItemDependency : SoftDeletableEntity
{
    public Guid WorkItemId { get; set; }

    public Guid DependsOnWorkItemId { get; set; }

    public DependencyKind Kind { get; set; } = DependencyKind.FinishToStart;

    public WorkItem? WorkItem { get; set; }

    public WorkItem? DependsOn { get; set; }
}

public class WorkItemLink : SoftDeletableEntity
{
    public Guid SourceWorkItemId { get; set; }

    public Guid TargetWorkItemId { get; set; }

    public WorkItemLinkType LinkType { get; set; } = WorkItemLinkType.Relates;

    public WorkItem? Source { get; set; }

    public WorkItem? Target { get; set; }
}
