namespace TaskWave.Domain.Identity;

public static class PermissionNames
{
    public const string OrganizationsRead = "organizations.read";
    public const string OrganizationsWrite = "organizations.write";
    public const string ProjectsRead = "projects.read";
    public const string ProjectsWrite = "projects.write";
    public const string WorkItemsRead = "workitems.read";
    public const string WorkItemsWrite = "workitems.write";
    public const string CommentsRead = "comments.read";
    public const string CommentsWrite = "comments.write";
    public const string UsersRead = "users.read";
    public const string UsersWrite = "users.write";
    public const string RolesRead = "roles.read";
    public const string RolesWrite = "roles.write";
    public const string PermissionsRead = "permissions.read";
    public const string PermissionsWrite = "permissions.write";
    public const string AttachmentsRead = "attachments.read";
    public const string AttachmentsWrite = "attachments.write";
    public const string NotificationsRead = "notifications.read";

    public static IReadOnlyList<string> All { get; } =
    [
        OrganizationsRead,
        OrganizationsWrite,
        ProjectsRead,
        ProjectsWrite,
        WorkItemsRead,
        WorkItemsWrite,
        CommentsRead,
        CommentsWrite,
        UsersRead,
        UsersWrite,
        RolesRead,
        RolesWrite,
        PermissionsRead,
        PermissionsWrite,
        AttachmentsRead,
        AttachmentsWrite,
        NotificationsRead
    ];
}
