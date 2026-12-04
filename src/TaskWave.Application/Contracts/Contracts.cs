using TaskWave.Domain.Enums;

namespace TaskWave.Application.Contracts;

public sealed record TokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt,
    Guid UserId,
    Guid OrganizationId,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Permissions);

public sealed record RegisterRequest(
    string Email,
    string Password,
    string DisplayName,
    string OrganizationName,
    bool AcceptTerms,
    string? CaptchaToken);

public sealed record LoginRequest(string Email, string Password, Guid? OrganizationId, string? CaptchaToken);

public sealed record RefreshRequest(string RefreshToken);

public sealed record LogoutRequest(string RefreshToken);

public sealed record OrganizationResponse(Guid Id, string Name, string Slug, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record OrganizationWriteRequest(string Name, string? Slug);

public sealed record ProjectResponse(
    Guid Id,
    Guid OrganizationId,
    string Key,
    string Name,
    string? Description,
    Guid? WorkflowId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record ProjectWriteRequest(string Key, string Name, string? Description);

public sealed record WorkflowStatusRequest(string Name, WorkflowCategory Category, int SortOrder, bool IsInitial, bool IsTerminal);

public sealed record WorkflowTransitionRequest(string FromStatus, string ToStatus, string Name);

public sealed record WorkflowWriteRequest(
    string Name,
    string? Description,
    IReadOnlyList<WorkflowStatusRequest> Statuses,
    IReadOnlyList<WorkflowTransitionRequest> Transitions);

public sealed record WorkflowStatusResponse(Guid Id, string Name, WorkflowCategory Category, int SortOrder, bool IsInitial, bool IsTerminal);

public sealed record WorkflowResponse(
    Guid Id,
    string Name,
    string? Description,
    IReadOnlyList<WorkflowStatusResponse> Statuses);

public sealed record WorkItemResponse(
    Guid Id,
    Guid ProjectId,
    string Code,
    int Number,
    string Title,
    string? Description,
    WorkItemKind Kind,
    string TypeName,
    WorkItemPriority Priority,
    Guid StatusId,
    string StatusName,
    Guid? AssigneeId,
    Guid ReporterId,
    Guid? ParentId,
    int? StoryPoints,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record WorkItemWriteRequest(
    Guid ProjectId,
    WorkItemKind Kind,
    string Title,
    string? Description,
    WorkItemPriority Priority,
    Guid? StatusId,
    Guid? AssigneeId,
    Guid? ParentId,
    int? StoryPoints);

public sealed record WorkItemUpdateRequest(
    string Title,
    string? Description,
    WorkItemPriority Priority,
    Guid? StatusId,
    Guid? AssigneeId,
    Guid? ParentId,
    int? StoryPoints);

public sealed record CommentResponse(Guid Id, Guid WorkItemId, Guid AuthorId, string Body, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record CommentWriteRequest(Guid WorkItemId, string Body);

public sealed record CommentUpdateRequest(string Body);

public sealed record UserResponse(Guid Id, string Email, string DisplayName, bool IsActive, string? PhoneNumber, Guid? RoleId, string? RoleName);

public sealed record UserWriteRequest(string Email, string DisplayName, string Password, Guid RoleId, string? PhoneNumber);

public sealed record UserUpdateRequest(string DisplayName, bool IsActive, Guid? RoleId, string? PhoneNumber);

public sealed record RoleResponse(Guid Id, string Name, string? Description, bool IsSystem, IReadOnlyList<string> Permissions);

public sealed record RoleWriteRequest(string Name, string? Description, IReadOnlyList<string> Permissions);

public sealed record PermissionResponse(Guid Id, string Key, string Description, bool IsSystem);

public sealed record PermissionWriteRequest(string Key, string Description);

public sealed record AttachmentResponse(Guid Id, Guid WorkItemId, string FileName, string ContentType, long SizeBytes, DateTimeOffset CreatedAt);

public sealed record NotificationResponse(Guid Id, string Title, string Body, NotificationChannel Channel, bool IsRead, DateTimeOffset CreatedAt);
