using TaskWave.Domain.Common;
using TaskWave.Domain.Enums;
using TaskWave.Domain.Projects;

namespace TaskWave.Domain.Workflows;

public class Workflow : SoftDeletableEntity
{
    public Guid OrganizationId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsCustom { get; set; } = true;

    public ICollection<WorkflowStatus> Statuses { get; set; } = new List<WorkflowStatus>();

    public ICollection<WorkflowTransition> Transitions { get; set; } = new List<WorkflowTransition>();

    public ICollection<ProjectWorkflow> Projects { get; set; } = new List<ProjectWorkflow>();
}

public class WorkflowStatus : SoftDeletableEntity
{
    public Guid WorkflowId { get; set; }

    public string Name { get; set; } = string.Empty;

    public WorkflowCategory Category { get; set; }

    public int SortOrder { get; set; }

    public bool IsInitial { get; set; }

    public bool IsTerminal { get; set; }

    public Workflow? Workflow { get; set; }
}

public class WorkflowTransition : SoftDeletableEntity
{
    public Guid WorkflowId { get; set; }

    public Guid FromStatusId { get; set; }

    public Guid ToStatusId { get; set; }

    public string Name { get; set; } = string.Empty;

    public Workflow? Workflow { get; set; }

    public WorkflowStatus? FromStatus { get; set; }

    public WorkflowStatus? ToStatus { get; set; }
}

public class ProjectWorkflow : SoftDeletableEntity
{
    public Guid ProjectId { get; set; }

    public Guid WorkflowId { get; set; }

    public bool IsDefault { get; set; }

    public Project? Project { get; set; }

    public Workflow? Workflow { get; set; }
}
