using TaskWave.Domain.Common;

namespace TaskWave.Domain.Identity;

public class User : SoftDeletableEntity
{
    public string Email { get; set; } = string.Empty;

    public string NormalizedEmail { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public string? PhoneNumberEncrypted { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<OrganizationUser> Memberships { get; set; } = new List<OrganizationUser>();

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();

    public ICollection<UserConsent> Consents { get; set; } = new List<UserConsent>();
}

public class Organization : SoftDeletableEntity
{
    public string Name { get; set; } = string.Empty;

    public string Slug { get; set; } = string.Empty;

    public ICollection<OrganizationUser> Members { get; set; } = new List<OrganizationUser>();

    public ICollection<Role> Roles { get; set; } = new List<Role>();

    public ICollection<Projects.Project> Projects { get; set; } = new List<Projects.Project>();
}

public class OrganizationUser : SoftDeletableEntity
{
    public Guid OrganizationId { get; set; }

    public Guid UserId { get; set; }

    public Guid RoleId { get; set; }

    public Organization? Organization { get; set; }

    public User? User { get; set; }

    public Role? Role { get; set; }
}

public class Role : SoftDeletableEntity
{
    public Guid OrganizationId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public bool IsSystem { get; set; }

    public Organization? Organization { get; set; }

    public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();

    public ICollection<OrganizationUser> Members { get; set; } = new List<OrganizationUser>();
}

public class Permission : SoftDeletableEntity
{
    public string Key { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public bool IsSystem { get; set; }

    public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
}

public class RolePermission : SoftDeletableEntity
{
    public Guid RoleId { get; set; }

    public Guid PermissionId { get; set; }

    public Role? Role { get; set; }

    public Permission? Permission { get; set; }
}

public class RefreshToken : AuditableEntity
{
    public Guid UserId { get; set; }

    public string TokenHash { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    public Guid? ReplacedByTokenId { get; set; }

    public string? CreatedByIp { get; set; }

    public User? User { get; set; }
}

public class UserConsent : SoftDeletableEntity
{
    public Guid UserId { get; set; }

    public string ConsentType { get; set; } = string.Empty;

    public string Version { get; set; } = "1";

    public bool Granted { get; set; }

    public DateTimeOffset GrantedAt { get; set; }

    public User? User { get; set; }
}
