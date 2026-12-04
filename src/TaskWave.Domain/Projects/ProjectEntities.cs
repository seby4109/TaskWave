using TaskWave.Domain.Common;
using TaskWave.Domain.Identity;

namespace TaskWave.Domain.Projects;

public class Project : SoftDeletableEntity
{
    public Guid OrganizationId { get; set; }

    public string Key { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public int NextWorkItemNumber { get; set; } = 1;

    public Organization? Organization { get; set; }

    public ICollection<Team> Teams { get; set; } = new List<Team>();

    public ICollection<WorkItems.WorkItem> WorkItems { get; set; } = new List<WorkItems.WorkItem>();

    public ICollection<Workflows.ProjectWorkflow> Workflows { get; set; } = new List<Workflows.ProjectWorkflow>();
}

public class Team : SoftDeletableEntity
{
    public Guid ProjectId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public Project? Project { get; set; }

    public ICollection<TeamMember> Members { get; set; } = new List<TeamMember>();
}

public class TeamMember : SoftDeletableEntity
{
    public Guid TeamId { get; set; }

    public Guid UserId { get; set; }

    public string RoleName { get; set; } = "Member";

    public Team? Team { get; set; }

    public User? User { get; set; }
}

public class Component : SoftDeletableEntity
{
    public Guid ProjectId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public Project? Project { get; set; }
}

public class Label : SoftDeletableEntity
{
    public Guid ProjectId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Color { get; set; } = "#2563eb";

    public Project? Project { get; set; }
}

public class Environment : SoftDeletableEntity
{
    public Guid ProjectId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public Project? Project { get; set; }
}

public class Version : SoftDeletableEntity
{
    public Guid ProjectId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateTimeOffset? ReleasedAt { get; set; }

    public Project? Project { get; set; }
}

public class Release : SoftDeletableEntity
{
    public Guid ProjectId { get; set; }

    public Guid? VersionId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public DateTimeOffset? ReleasedAt { get; set; }

    public Project? Project { get; set; }

    public Version? Version { get; set; }
}

public class Milestone : SoftDeletableEntity
{
    public Guid ProjectId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public DateTimeOffset? DueOn { get; set; }

    public Project? Project { get; set; }
}
