using TaskWave.Domain.Enums;
using TaskWave.Domain.Workflows;

namespace TaskWave.Application.Workflows;

public static class DefaultWorkflowFactory
{
    public static WorkflowBundle Create(Guid organizationId, string name)
    {
        var workflow = new Workflow
        {
            OrganizationId = organizationId,
            Name = name,
            Description = "Default delivery workflow",
            IsCustom = true
        };

        var backlog = Status(workflow.Id, "Backlog", WorkflowCategory.Todo, 1, initial: true, terminal: false);
        var progress = Status(workflow.Id, "In Progress", WorkflowCategory.InProgress, 2, false, false);
        var review = Status(workflow.Id, "In Review", WorkflowCategory.InProgress, 3, false, false);
        var done = Status(workflow.Id, "Done", WorkflowCategory.Done, 4, false, true);
        var statuses = new List<WorkflowStatus> { backlog, progress, review, done };
        var transitions = new List<WorkflowTransition>();
        Link(transitions, workflow.Id, backlog, progress);
        Link(transitions, workflow.Id, progress, review);
        Link(transitions, workflow.Id, review, done);
        return new WorkflowBundle(workflow, statuses, transitions);
    }

    private static WorkflowStatus Status(Guid workflowId, string name, WorkflowCategory category, int order, bool initial, bool terminal) =>
        new()
        {
            WorkflowId = workflowId,
            Name = name,
            Category = category,
            SortOrder = order,
            IsInitial = initial,
            IsTerminal = terminal
        };

    private static void Link(List<WorkflowTransition> transitions, Guid workflowId, WorkflowStatus from, WorkflowStatus to)
    {
        transitions.Add(new WorkflowTransition
        {
            WorkflowId = workflowId,
            FromStatusId = from.Id,
            ToStatusId = to.Id,
            Name = $"{from.Name} to {to.Name}"
        });
        transitions.Add(new WorkflowTransition
        {
            WorkflowId = workflowId,
            FromStatusId = to.Id,
            ToStatusId = from.Id,
            Name = $"{to.Name} to {from.Name}"
        });
    }
}

public sealed record WorkflowBundle(
    Workflow Workflow,
    IReadOnlyList<WorkflowStatus> Statuses,
    IReadOnlyList<WorkflowTransition> Transitions);
