using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskWave.API.Security;
using TaskWave.Application.Abstractions;
using TaskWave.Application.Common;
using TaskWave.Application.Contracts;
using TaskWave.Application.Security;
using TaskWave.Application.Services;
using TaskWave.Domain.Identity;

namespace TaskWave.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<ActionResult<TokenResponse>> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken) =>
        Ok(await auth.RegisterAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<TokenResponse>> Login([FromBody] LoginRequest request, CancellationToken cancellationToken) =>
        Ok(await auth.LoginAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<TokenResponse>> Refresh([FromBody] RefreshRequest request, CancellationToken cancellationToken) =>
        Ok(await auth.RefreshAsync(request, cancellationToken));

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken cancellationToken)
    {
        await auth.LogoutAsync(request, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Authorize]
[Route("api/organizations")]
public sealed class OrganizationsController(OrganizationService organizations) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionNames.OrganizationsRead)]
    public async Task<ActionResult<PagedResult<OrganizationResponse>>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        Ok(await organizations.ListAsync(page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [HasPermission(PermissionNames.OrganizationsRead)]
    public async Task<ActionResult<OrganizationResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await organizations.GetAsync(id, cancellationToken));

    [HttpPost]
    [HasPermission(PermissionNames.OrganizationsWrite)]
    public async Task<ActionResult<OrganizationResponse>> Create([FromBody] OrganizationWriteRequest request, CancellationToken cancellationToken)
    {
        var created = await organizations.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(PermissionNames.OrganizationsWrite)]
    public async Task<ActionResult<OrganizationResponse>> Update(Guid id, [FromBody] OrganizationWriteRequest request, CancellationToken cancellationToken) =>
        Ok(await organizations.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [HasPermission(PermissionNames.OrganizationsWrite)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await organizations.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Authorize]
[Route("api/projects")]
public sealed class ProjectsController(ProjectService projects) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionNames.ProjectsRead)]
    public async Task<ActionResult<PagedResult<ProjectResponse>>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        Ok(await projects.ListAsync(page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [HasPermission(PermissionNames.ProjectsRead)]
    public async Task<ActionResult<ProjectResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await projects.GetAsync(id, cancellationToken));

    [HttpPost]
    [HasPermission(PermissionNames.ProjectsWrite)]
    public async Task<ActionResult<ProjectResponse>> Create([FromBody] ProjectWriteRequest request, CancellationToken cancellationToken)
    {
        var created = await projects.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(PermissionNames.ProjectsWrite)]
    public async Task<ActionResult<ProjectResponse>> Update(Guid id, [FromBody] ProjectWriteRequest request, CancellationToken cancellationToken) =>
        Ok(await projects.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [HasPermission(PermissionNames.ProjectsWrite)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await projects.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:guid}/workflow")]
    [HasPermission(PermissionNames.ProjectsRead)]
    public async Task<ActionResult<WorkflowResponse>> GetWorkflow(Guid id, CancellationToken cancellationToken) =>
        Ok(await projects.GetWorkflowAsync(id, cancellationToken));

    [HttpPut("{id:guid}/workflow")]
    [HasPermission(PermissionNames.ProjectsWrite)]
    public async Task<ActionResult<WorkflowResponse>> ReplaceWorkflow(Guid id, [FromBody] WorkflowWriteRequest request, CancellationToken cancellationToken) =>
        Ok(await projects.ReplaceWorkflowAsync(id, request, cancellationToken));
}

[ApiController]
[Authorize]
[Route("api/work-items")]
public sealed class WorkItemsController(WorkItemService workItems, AttachmentService attachments) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionNames.WorkItemsRead)]
    public async Task<ActionResult<PagedResult<WorkItemResponse>>> List([FromQuery] Guid? projectId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        Ok(await workItems.ListAsync(projectId, page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [HasPermission(PermissionNames.WorkItemsRead)]
    public async Task<ActionResult<WorkItemResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await workItems.GetAsync(id, cancellationToken));

    [HttpPost]
    [HasPermission(PermissionNames.WorkItemsWrite)]
    public async Task<ActionResult<WorkItemResponse>> Create([FromBody] WorkItemWriteRequest request, CancellationToken cancellationToken)
    {
        var created = await workItems.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(PermissionNames.WorkItemsWrite)]
    public async Task<ActionResult<WorkItemResponse>> Update(Guid id, [FromBody] WorkItemUpdateRequest request, CancellationToken cancellationToken) =>
        Ok(await workItems.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [HasPermission(PermissionNames.WorkItemsWrite)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await workItems.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/attachments")]
    [HasPermission(PermissionNames.AttachmentsWrite)]
    [RequestSizeLimit(25_000_000)]
    public async Task<ActionResult<AttachmentResponse>> Upload(Guid id, IFormFile file, CancellationToken cancellationToken)
    {
        await using var stream = file.OpenReadStream();
        var created = await attachments.UploadAsync(id, file.FileName, file.ContentType, stream, file.Length, cancellationToken);
        return Created($"/api/attachments/{created.Id}", created);
    }
}

[ApiController]
[Authorize]
[Route("api/comments")]
public sealed class CommentsController(CommentService comments) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionNames.CommentsRead)]
    public async Task<ActionResult<PagedResult<CommentResponse>>> List([FromQuery] Guid? workItemId, [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        Ok(await comments.ListAsync(workItemId, page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [HasPermission(PermissionNames.CommentsRead)]
    public async Task<ActionResult<CommentResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await comments.GetAsync(id, cancellationToken));

    [HttpPost]
    [HasPermission(PermissionNames.CommentsWrite)]
    public async Task<ActionResult<CommentResponse>> Create([FromBody] CommentWriteRequest request, CancellationToken cancellationToken)
    {
        var created = await comments.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(PermissionNames.CommentsWrite)]
    public async Task<ActionResult<CommentResponse>> Update(Guid id, [FromBody] CommentUpdateRequest request, CancellationToken cancellationToken) =>
        Ok(await comments.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [HasPermission(PermissionNames.CommentsWrite)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await comments.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController(UserAdminService users) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionNames.UsersRead)]
    public async Task<ActionResult<PagedResult<UserResponse>>> List([FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken cancellationToken = default) =>
        Ok(await users.ListAsync(page, pageSize, cancellationToken));

    [HttpGet("{id:guid}")]
    [HasPermission(PermissionNames.UsersRead)]
    public async Task<ActionResult<UserResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await users.GetAsync(id, cancellationToken));

    [HttpPost]
    [HasPermission(PermissionNames.UsersWrite)]
    public async Task<ActionResult<UserResponse>> Create([FromBody] UserWriteRequest request, CancellationToken cancellationToken)
    {
        var created = await users.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(PermissionNames.UsersWrite)]
    public async Task<ActionResult<UserResponse>> Update(Guid id, [FromBody] UserUpdateRequest request, CancellationToken cancellationToken) =>
        Ok(await users.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [HasPermission(PermissionNames.UsersWrite)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await users.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Authorize]
[Route("api/roles")]
public sealed class RolesController(RoleAdminService roles) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionNames.RolesRead)]
    public async Task<ActionResult<IReadOnlyList<RoleResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await roles.ListAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    [HasPermission(PermissionNames.RolesRead)]
    public async Task<ActionResult<RoleResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await roles.GetAsync(id, cancellationToken));

    [HttpPost]
    [HasPermission(PermissionNames.RolesWrite)]
    public async Task<ActionResult<RoleResponse>> Create([FromBody] RoleWriteRequest request, CancellationToken cancellationToken)
    {
        var created = await roles.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(PermissionNames.RolesWrite)]
    public async Task<ActionResult<RoleResponse>> Update(Guid id, [FromBody] RoleWriteRequest request, CancellationToken cancellationToken) =>
        Ok(await roles.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [HasPermission(PermissionNames.RolesWrite)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await roles.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Authorize]
[Route("api/permissions")]
public sealed class PermissionsController(PermissionAdminService permissions) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionNames.PermissionsRead)]
    public async Task<ActionResult<IReadOnlyList<PermissionResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await permissions.ListAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    [HasPermission(PermissionNames.PermissionsRead)]
    public async Task<ActionResult<PermissionResponse>> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(await permissions.GetAsync(id, cancellationToken));

    [HttpPost]
    [HasPermission(PermissionNames.PermissionsWrite)]
    public async Task<ActionResult<PermissionResponse>> Create([FromBody] PermissionWriteRequest request, CancellationToken cancellationToken)
    {
        var created = await permissions.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [HasPermission(PermissionNames.PermissionsWrite)]
    public async Task<ActionResult<PermissionResponse>> Update(Guid id, [FromBody] PermissionWriteRequest request, CancellationToken cancellationToken) =>
        Ok(await permissions.UpdateAsync(id, request, cancellationToken));

    [HttpDelete("{id:guid}")]
    [HasPermission(PermissionNames.PermissionsWrite)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await permissions.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Authorize]
[Route("api/attachments")]
public sealed class AttachmentsController(AttachmentService attachments) : ControllerBase
{
    [HttpGet("{id:guid}")]
    [HasPermission(PermissionNames.AttachmentsRead)]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
    {
        var (metadata, content) = await attachments.DownloadAsync(id, cancellationToken);
        return File(content, metadata.ContentType, metadata.FileName);
    }

    [HttpDelete("{id:guid}")]
    [HasPermission(PermissionNames.AttachmentsWrite)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await attachments.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Authorize]
[Route("api/search")]
public sealed class SearchController(ISearchProvider search, IMetricsProvider metrics, OrganizationGuard guard) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionNames.WorkItemsRead)]
    public async Task<ActionResult<IReadOnlyList<SearchHit>>> Search([FromQuery] string q, [FromQuery] int limit = 20, CancellationToken cancellationToken = default)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var hits = await search.SearchAsync(q, guard.OrganizationId, limit, cancellationToken);
        metrics.RecordSearch(hits.Count);
        return Ok(hits);
    }
}

[ApiController]
[Authorize]
[Route("api/notifications")]
public sealed class NotificationsController(NotificationService notifications) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionNames.NotificationsRead)]
    public async Task<ActionResult<IReadOnlyList<NotificationResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await notifications.ListMineAsync(cancellationToken));

    [HttpPost("{id:guid}/read")]
    [HasPermission(PermissionNames.NotificationsRead)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        await notifications.MarkReadAsync(id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[AllowAnonymous]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok", service = "TaskWave.API" });
}
