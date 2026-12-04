using Microsoft.EntityFrameworkCore;
using TaskWave.Application.Abstractions;
using TaskWave.Application.Common;
using TaskWave.Application.Contracts;
using TaskWave.Application.Security;
using TaskWave.Application.Workflows;
using TaskWave.Domain.Common;
using TaskWave.Domain.Enums;
using TaskWave.Domain.Identity;
using TaskWave.Domain.Projects;
using TaskWave.Domain.WorkItems;
using TaskWave.Domain.Workflows;

namespace TaskWave.Application.Services;

public sealed class OrganizationService(ITaskWaveData data, OrganizationGuard guard, ICurrentUser currentUser)
{
    public async Task<PagedResult<OrganizationResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var userId = guard.UserId;
        (page, pageSize) = Paging.Normalize(page, pageSize);
        var query =
            from membership in data.OrganizationUsers.Query
            join organization in data.Organizations.Query on membership.OrganizationId equals organization.Id
            where membership.UserId == userId
            select organization;
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(organization => organization.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(organization => new OrganizationResponse(organization.Id, organization.Name, organization.Slug, organization.CreatedAt, organization.UpdatedAt))
            .ToListAsync(cancellationToken);
        return new PagedResult<OrganizationResponse>(items, page, pageSize, total);
    }

    public async Task<OrganizationResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        if (id != guard.OrganizationId && !await BelongsAsync(id, cancellationToken))
        {
            throw new ForbiddenException("You cannot access that organization.");
        }

        var organization = await data.Organizations.Query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException("Organization was not found.");
        return Map(organization);
    }

    public async Task<OrganizationResponse> CreateAsync(OrganizationWriteRequest request, CancellationToken cancellationToken)
    {
        var userId = guard.UserId;
        var name = RequireName(request.Name);
        var slug = NamingRules.Slug(string.IsNullOrWhiteSpace(request.Slug) ? name : request.Slug);
        if (string.IsNullOrWhiteSpace(slug))
        {
            throw new DomainValidationException("Organization slug is invalid.");
        }

        if (await data.Organizations.Query.AnyAsync(organization => organization.Slug == slug, cancellationToken))
        {
            throw new ConflictException("Organization slug is already in use.");
        }

        var organization = new Organization { Name = name, Slug = slug };
        var permissions = await data.Permissions.Query.Where(permission => permission.IsSystem).ToListAsync(cancellationToken);
        var role = new Role
        {
            OrganizationId = organization.Id,
            Name = "Admin",
            Description = "Organization administrator",
            IsSystem = true
        };
        await data.Organizations.AddAsync(organization, cancellationToken);
        await data.Roles.AddAsync(role, cancellationToken);
        foreach (var permission in permissions)
        {
            await data.RolePermissions.AddAsync(new RolePermission { RoleId = role.Id, PermissionId = permission.Id }, cancellationToken);
        }

        await data.OrganizationUsers.AddAsync(new OrganizationUser
        {
            OrganizationId = organization.Id,
            UserId = userId,
            RoleId = role.Id
        }, cancellationToken);
        await EnsureWorkItemTypesAsync(data, organization.Id, cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        return Map(organization);
    }

    public async Task<OrganizationResponse> UpdateAsync(Guid id, OrganizationWriteRequest request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        if (id != guard.OrganizationId)
        {
            throw new ForbiddenException("You can only update the active organization.");
        }

        var organization = await data.Organizations.Query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException("Organization was not found.");
        organization.Name = RequireName(request.Name);
        if (!string.IsNullOrWhiteSpace(request.Slug))
        {
            var slug = NamingRules.Slug(request.Slug);
            if (slug != organization.Slug && await data.Organizations.Query.AnyAsync(item => item.Slug == slug && item.Id != id, cancellationToken))
            {
                throw new ConflictException("Organization slug is already in use.");
            }

            organization.Slug = slug;
        }

        await data.SaveChangesAsync(cancellationToken);
        return Map(organization);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        if (id != guard.OrganizationId)
        {
            throw new ForbiddenException("You can only delete the active organization.");
        }

        var organization = await data.Organizations.Query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException("Organization was not found.");
        data.Organizations.Remove(organization);
        await data.SaveChangesAsync(cancellationToken);
    }

    private async Task<bool> BelongsAsync(Guid organizationId, CancellationToken cancellationToken) =>
        await data.OrganizationUsers.Query.AnyAsync(
            membership => membership.OrganizationId == organizationId && membership.UserId == currentUser.UserId,
            cancellationToken);

    internal static async Task EnsureWorkItemTypesAsync(ITaskWaveData data, Guid organizationId, CancellationToken cancellationToken)
    {
        var existing = await data.WorkItemTypes.Query
            .Where(type => type.OrganizationId == organizationId)
            .Select(type => type.Kind)
            .ToListAsync(cancellationToken);
        foreach (var kind in Enum.GetValues<WorkItemKind>())
        {
            if (existing.Contains(kind))
            {
                continue;
            }

            await data.WorkItemTypes.AddAsync(new WorkItemType
            {
                OrganizationId = organizationId,
                Name = kind.ToString(),
                Kind = kind,
                IsSystem = true
            }, cancellationToken);
        }
    }

    private static string RequireName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Name is required.");
        }

        return name.Trim();
    }

    private static OrganizationResponse Map(Organization organization) =>
        new(organization.Id, organization.Name, organization.Slug, organization.CreatedAt, organization.UpdatedAt);
}

public sealed class ProjectService(ITaskWaveData data, OrganizationGuard guard)
{
    public async Task<PagedResult<ProjectResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        (page, pageSize) = Paging.Normalize(page, pageSize);
        var organizationId = guard.OrganizationId;
        var query = data.Projects.Query.Where(project => project.OrganizationId == organizationId);
        var total = await query.CountAsync(cancellationToken);
        var projects = await query.OrderBy(project => project.Name).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var ids = projects.Select(project => project.Id).ToArray();
        var links = await data.ProjectWorkflows.Query.Where(link => ids.Contains(link.ProjectId) && link.IsDefault).ToListAsync(cancellationToken);
        var items = projects.Select(project => Map(project, links.FirstOrDefault(link => link.ProjectId == project.Id)?.WorkflowId)).ToList();
        return new PagedResult<ProjectResponse>(items, page, pageSize, total);
    }

    public async Task<ProjectResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var project = await LoadAsync(id, cancellationToken);
        var workflowId = await data.ProjectWorkflows.Query
            .Where(link => link.ProjectId == project.Id && link.IsDefault)
            .Select(link => (Guid?)link.WorkflowId)
            .FirstOrDefaultAsync(cancellationToken);
        return Map(project, workflowId);
    }

    public async Task<ProjectResponse> CreateAsync(ProjectWriteRequest request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var key = NamingRules.ProjectKey(request.Key);
        if (key.Length is < 2 or > 10)
        {
            throw new DomainValidationException("Project key must be 2 to 10 letters or digits.");
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException("Project name is required.");
        }

        var organizationId = guard.OrganizationId;
        if (await data.Projects.Query.AnyAsync(project => project.OrganizationId == organizationId && project.Key == key, cancellationToken))
        {
            throw new ConflictException("Project key is already in use.");
        }

        var project = new Project
        {
            OrganizationId = organizationId,
            Key = key,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            NextWorkItemNumber = 1
        };
        var bundle = DefaultWorkflowFactory.Create(organizationId, $"{project.Name} workflow");
        var link = new ProjectWorkflow
        {
            ProjectId = project.Id,
            WorkflowId = bundle.Workflow.Id,
            IsDefault = true
        };
        await data.Projects.AddAsync(project, cancellationToken);
        await data.Workflows.AddAsync(bundle.Workflow, cancellationToken);
        foreach (var status in bundle.Statuses)
        {
            await data.WorkflowStatuses.AddAsync(status, cancellationToken);
        }

        foreach (var transition in bundle.Transitions)
        {
            await data.WorkflowTransitions.AddAsync(transition, cancellationToken);
        }

        await data.ProjectWorkflows.AddAsync(link, cancellationToken);
        await OrganizationService.EnsureWorkItemTypesAsync(data, organizationId, cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        return Map(project, bundle.Workflow.Id);
    }

    public async Task<ProjectResponse> UpdateAsync(Guid id, ProjectWriteRequest request, CancellationToken cancellationToken)
    {
        var project = await LoadAsync(id, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException("Project name is required.");
        }

        var key = NamingRules.ProjectKey(request.Key);
        if (key.Length is < 2 or > 10)
        {
            throw new DomainValidationException("Project key must be 2 to 10 letters or digits.");
        }

        if (key != project.Key && await data.Projects.Query.AnyAsync(item => item.OrganizationId == project.OrganizationId && item.Key == key && item.Id != project.Id, cancellationToken))
        {
            throw new ConflictException("Project key is already in use.");
        }

        project.Key = key;
        project.Name = request.Name.Trim();
        project.Description = request.Description?.Trim();
        await data.SaveChangesAsync(cancellationToken);
        var workflowId = await data.ProjectWorkflows.Query.Where(link => link.ProjectId == project.Id && link.IsDefault).Select(link => (Guid?)link.WorkflowId).FirstOrDefaultAsync(cancellationToken);
        return Map(project, workflowId);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var project = await LoadAsync(id, cancellationToken);
        data.Projects.Remove(project);
        await data.SaveChangesAsync(cancellationToken);
    }

    public async Task<WorkflowResponse> GetWorkflowAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var project = await LoadAsync(projectId, cancellationToken);
        var workflowId = await data.ProjectWorkflows.Query
            .Where(link => link.ProjectId == project.Id && link.IsDefault)
            .Select(link => link.WorkflowId)
            .FirstOrDefaultAsync(cancellationToken);
        if (workflowId == Guid.Empty)
        {
            throw new NotFoundException("Project workflow was not found.");
        }

        return await MapWorkflowAsync(workflowId, cancellationToken);
    }

    public async Task<WorkflowResponse> ReplaceWorkflowAsync(Guid projectId, WorkflowWriteRequest request, CancellationToken cancellationToken)
    {
        var project = await LoadAsync(projectId, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new DomainValidationException("Workflow name is required.");
        }

        if (request.Statuses.Count == 0)
        {
            throw new DomainValidationException("A workflow needs at least one status.");
        }

        if (request.Statuses.Count(status => status.IsInitial) != 1)
        {
            throw new DomainValidationException("A workflow needs exactly one initial status.");
        }

        var link = await data.ProjectWorkflows.Query.FirstOrDefaultAsync(item => item.ProjectId == project.Id && item.IsDefault, cancellationToken)
            ?? throw new NotFoundException("Project workflow was not found.");
        var workflow = await data.Workflows.Query.FirstOrDefaultAsync(item => item.Id == link.WorkflowId, cancellationToken)
            ?? throw new NotFoundException("Workflow was not found.");
        var openItems = await data.WorkItems.Query.AnyAsync(item => item.ProjectId == project.Id, cancellationToken);
        if (openItems)
        {
            throw new ConflictException("Replace the workflow before work items are created, or add statuses without removing the ones in use.");
        }

        var existingStatuses = await data.WorkflowStatuses.Query.Where(status => status.WorkflowId == workflow.Id).ToListAsync(cancellationToken);
        var existingTransitions = await data.WorkflowTransitions.Query.Where(transition => transition.WorkflowId == workflow.Id).ToListAsync(cancellationToken);
        foreach (var transition in existingTransitions)
        {
            data.WorkflowTransitions.Remove(transition);
        }

        foreach (var status in existingStatuses)
        {
            data.WorkflowStatuses.Remove(status);
        }

        workflow.Name = request.Name.Trim();
        workflow.Description = request.Description?.Trim();
        workflow.IsCustom = true;
        var created = new Dictionary<string, WorkflowStatus>(StringComparer.OrdinalIgnoreCase);
        foreach (var status in request.Statuses.OrderBy(item => item.SortOrder))
        {
            if (string.IsNullOrWhiteSpace(status.Name))
            {
                throw new DomainValidationException("Status name is required.");
            }

            if (created.ContainsKey(status.Name.Trim()))
            {
                throw new DomainValidationException($"Status '{status.Name}' is duplicated.");
            }

            var entity = new WorkflowStatus
            {
                WorkflowId = workflow.Id,
                Name = status.Name.Trim(),
                Category = status.Category,
                SortOrder = status.SortOrder,
                IsInitial = status.IsInitial,
                IsTerminal = status.IsTerminal
            };
            created[entity.Name] = entity;
            await data.WorkflowStatuses.AddAsync(entity, cancellationToken);
        }

        foreach (var transition in request.Transitions)
        {
            if (!created.TryGetValue(transition.FromStatus.Trim(), out var from) || !created.TryGetValue(transition.ToStatus.Trim(), out var to))
            {
                throw new DomainValidationException($"Transition '{transition.FromStatus}' to '{transition.ToStatus}' references an unknown status.");
            }

            await data.WorkflowTransitions.AddAsync(new WorkflowTransition
            {
                WorkflowId = workflow.Id,
                FromStatusId = from.Id,
                ToStatusId = to.Id,
                Name = string.IsNullOrWhiteSpace(transition.Name) ? $"{from.Name} to {to.Name}" : transition.Name.Trim()
            }, cancellationToken);
        }

        await data.SaveChangesAsync(cancellationToken);
        return await MapWorkflowAsync(workflow.Id, cancellationToken);
    }

    private async Task<Project> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        return await data.Projects.Query.FirstOrDefaultAsync(project => project.Id == id && project.OrganizationId == guard.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("Project was not found.");
    }

    private async Task<WorkflowResponse> MapWorkflowAsync(Guid workflowId, CancellationToken cancellationToken)
    {
        var workflow = await data.Workflows.Query.FirstAsync(item => item.Id == workflowId, cancellationToken);
        var statuses = await data.WorkflowStatuses.Query.Where(status => status.WorkflowId == workflowId).OrderBy(status => status.SortOrder).ToListAsync(cancellationToken);
        return new WorkflowResponse(
            workflow.Id,
            workflow.Name,
            workflow.Description,
            statuses.Select(status => new WorkflowStatusResponse(status.Id, status.Name, status.Category, status.SortOrder, status.IsInitial, status.IsTerminal)).ToList());
    }

    private static ProjectResponse Map(Project project, Guid? workflowId) =>
        new(project.Id, project.OrganizationId, project.Key, project.Name, project.Description, workflowId, project.CreatedAt, project.UpdatedAt);
}
