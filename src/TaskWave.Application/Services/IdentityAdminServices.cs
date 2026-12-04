using Microsoft.EntityFrameworkCore;
using TaskWave.Application.Abstractions;
using TaskWave.Application.Common;
using TaskWave.Application.Contracts;
using TaskWave.Application.Security;
using TaskWave.Domain.Common;
using TaskWave.Domain.Identity;

namespace TaskWave.Application.Services;

public sealed class UserAdminService(ITaskWaveData data, OrganizationGuard guard, IPasswordHasher passwordHasher, IEncryptionService encryption)
{
    public async Task<PagedResult<UserResponse>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        (page, pageSize) = Paging.Normalize(page, pageSize);
        var query = MembershipQuery();
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderBy(row => row.User.DisplayName).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<UserResponse>(rows.Select(Map).ToList(), page, pageSize, total);
    }

    public async Task<UserResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var row = await MembershipQuery().FirstOrDefaultAsync(item => item.User.Id == id, cancellationToken)
            ?? throw new NotFoundException("User was not found.");
        return Map(row);
    }

    public async Task<UserResponse> CreateAsync(UserWriteRequest request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        AuthService.ValidatePassword(request.Password);
        if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@'))
        {
            throw new DomainValidationException("A valid email is required.");
        }

        var role = await LoadRoleAsync(request.RoleId, cancellationToken);
        var normalized = NamingRules.NormalizeEmail(request.Email);
        var user = await data.Users.Query.FirstOrDefaultAsync(item => item.NormalizedEmail == normalized, cancellationToken);
        if (user is null)
        {
            user = new User
            {
                Email = request.Email.Trim(),
                NormalizedEmail = normalized,
                DisplayName = request.DisplayName.Trim(),
                PasswordHash = passwordHasher.Hash(request.Password),
                IsActive = true,
                PhoneNumberEncrypted = EncryptPhone(request.PhoneNumber)
            };
            await data.Users.AddAsync(user, cancellationToken);
        }
        else if (await data.OrganizationUsers.Query.AnyAsync(membership => membership.OrganizationId == guard.OrganizationId && membership.UserId == user.Id, cancellationToken))
        {
            throw new ConflictException("User is already a member of this organization.");
        }

        await data.OrganizationUsers.AddAsync(new OrganizationUser
        {
            OrganizationId = guard.OrganizationId,
            UserId = user.Id,
            RoleId = role.Id
        }, cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        return new UserResponse(user.Id, user.Email, user.DisplayName, user.IsActive, DecryptPhone(user.PhoneNumberEncrypted), role.Id, role.Name);
    }

    public async Task<UserResponse> UpdateAsync(Guid id, UserUpdateRequest request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var membership = await data.OrganizationUsers.Query.FirstOrDefaultAsync(item => item.OrganizationId == guard.OrganizationId && item.UserId == id, cancellationToken)
            ?? throw new NotFoundException("User was not found.");
        var user = await data.Users.Query.FirstAsync(item => item.Id == id, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.DisplayName))
        {
            throw new DomainValidationException("Display name is required.");
        }

        user.DisplayName = request.DisplayName.Trim();
        user.IsActive = request.IsActive;
        user.PhoneNumberEncrypted = EncryptPhone(request.PhoneNumber);
        if (request.RoleId is Guid roleId)
        {
            var role = await LoadRoleAsync(roleId, cancellationToken);
            membership.RoleId = role.Id;
        }

        await data.SaveChangesAsync(cancellationToken);
        return (await GetAsync(id, cancellationToken));
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        if (id == guard.UserId)
        {
            throw new ConflictException("You cannot remove your own account.");
        }

        var membership = await data.OrganizationUsers.Query.FirstOrDefaultAsync(item => item.OrganizationId == guard.OrganizationId && item.UserId == id, cancellationToken)
            ?? throw new NotFoundException("User was not found.");
        data.OrganizationUsers.Remove(membership);
        await data.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<MembershipRow> MembershipQuery() =>
        from membership in data.OrganizationUsers.Query
        join user in data.Users.Query on membership.UserId equals user.Id
        join role in data.Roles.Query on membership.RoleId equals role.Id
        where membership.OrganizationId == guard.OrganizationId
        select new MembershipRow(user, role.Id, role.Name);

    private async Task<Role> LoadRoleAsync(Guid roleId, CancellationToken cancellationToken) =>
        await data.Roles.Query.FirstOrDefaultAsync(role => role.Id == roleId && role.OrganizationId == guard.OrganizationId, cancellationToken)
        ?? throw new NotFoundException("Role was not found.");

    private string? EncryptPhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? null : encryption.Encrypt(phone.Trim());

    private string? DecryptPhone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return encryption.Decrypt(value);
    }

    private UserResponse Map(MembershipRow row) =>
        new(row.User.Id, row.User.Email, row.User.DisplayName, row.User.IsActive, DecryptPhone(row.User.PhoneNumberEncrypted), row.RoleId, row.RoleName);

    private sealed record MembershipRow(User User, Guid RoleId, string RoleName);
}

public sealed class RoleAdminService(ITaskWaveData data, OrganizationGuard guard, ICacheProvider cache)
{
    public async Task<IReadOnlyList<RoleResponse>> ListAsync(CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var roles = await data.Roles.Query.Where(role => role.OrganizationId == guard.OrganizationId).OrderBy(role => role.Name).ToListAsync(cancellationToken);
        var responses = new List<RoleResponse>(roles.Count);
        foreach (var role in roles)
        {
            responses.Add(await MapAsync(role, cancellationToken));
        }

        return responses;
    }

    public async Task<RoleResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await LoadAsync(id, cancellationToken);
        return await MapAsync(role, cancellationToken);
    }

    public async Task<RoleResponse> CreateAsync(RoleWriteRequest request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var name = RequireName(request.Name);
        if (await data.Roles.Query.AnyAsync(role => role.OrganizationId == guard.OrganizationId && role.Name == name, cancellationToken))
        {
            throw new ConflictException("Role name is already in use.");
        }

        var role = new Role
        {
            OrganizationId = guard.OrganizationId,
            Name = name,
            Description = request.Description?.Trim(),
            IsSystem = false
        };
        await data.Roles.AddAsync(role, cancellationToken);
        await ReplacePermissionsAsync(role.Id, request.Permissions, cancellationToken);
        await cache.RemoveAsync($"permissions:{guard.OrganizationId}", cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        return await MapAsync(role, cancellationToken);
    }

    public async Task<RoleResponse> UpdateAsync(Guid id, RoleWriteRequest request, CancellationToken cancellationToken)
    {
        var role = await LoadAsync(id, cancellationToken);
        var name = RequireName(request.Name);
        if (!string.Equals(role.Name, name, StringComparison.Ordinal) &&
            await data.Roles.Query.AnyAsync(item => item.OrganizationId == guard.OrganizationId && item.Name == name && item.Id != role.Id, cancellationToken))
        {
            throw new ConflictException("Role name is already in use.");
        }

        role.Name = name;
        role.Description = request.Description?.Trim();
        var existing = await data.RolePermissions.Query.Where(link => link.RoleId == role.Id).ToListAsync(cancellationToken);
        foreach (var link in existing)
        {
            data.RolePermissions.Remove(link);
        }

        await ReplacePermissionsAsync(role.Id, request.Permissions, cancellationToken);
        await cache.RemoveAsync($"permissions:{guard.OrganizationId}", cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        return await MapAsync(role, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var role = await LoadAsync(id, cancellationToken);
        if (role.IsSystem)
        {
            throw new ConflictException("System roles cannot be deleted.");
        }

        if (await data.OrganizationUsers.Query.AnyAsync(membership => membership.RoleId == role.Id, cancellationToken))
        {
            throw new ConflictException("Role is still assigned to members.");
        }

        data.Roles.Remove(role);
        await data.SaveChangesAsync(cancellationToken);
    }

    private async Task<Role> LoadAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        return await data.Roles.Query.FirstOrDefaultAsync(role => role.Id == id && role.OrganizationId == guard.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("Role was not found.");
    }

    private async Task ReplacePermissionsAsync(Guid roleId, IReadOnlyList<string> keys, CancellationToken cancellationToken)
    {
        var distinct = keys.Where(key => !string.IsNullOrWhiteSpace(key)).Select(key => key.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var permissions = await data.Permissions.Query.Where(permission => distinct.Contains(permission.Key)).ToListAsync(cancellationToken);
        if (permissions.Count != distinct.Length)
        {
            throw new DomainValidationException("One or more permissions do not exist.");
        }

        foreach (var permission in permissions)
        {
            await data.RolePermissions.AddAsync(new RolePermission { RoleId = roleId, PermissionId = permission.Id }, cancellationToken);
        }
    }

    private async Task<RoleResponse> MapAsync(Role role, CancellationToken cancellationToken)
    {
        var keys = await (
            from link in data.RolePermissions.Query
            join permission in data.Permissions.Query on link.PermissionId equals permission.Id
            where link.RoleId == role.Id
            orderby permission.Key
            select permission.Key).ToListAsync(cancellationToken);
        return new RoleResponse(role.Id, role.Name, role.Description, role.IsSystem, keys);
    }

    private static string RequireName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainValidationException("Role name is required.");
        }

        return name.Trim();
    }
}

public sealed class PermissionAdminService(ITaskWaveData data, OrganizationGuard guard, ICacheProvider cache)
{
    public async Task<IReadOnlyList<PermissionResponse>> ListAsync(CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var cached = await cache.GetAsync<List<PermissionResponse>>("permissions:catalog", cancellationToken);
        if (cached is not null)
        {
            return cached;
        }

        var items = await data.Permissions.Query.OrderBy(permission => permission.Key)
            .Select(permission => new PermissionResponse(permission.Id, permission.Key, permission.Description, permission.IsSystem))
            .ToListAsync(cancellationToken);
        await cache.SetAsync("permissions:catalog", items, TimeSpan.FromMinutes(5), cancellationToken);
        return items;
    }

    public async Task<PermissionResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var permission = await data.Permissions.Query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException("Permission was not found.");
        return Map(permission);
    }

    public async Task<PermissionResponse> CreateAsync(PermissionWriteRequest request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var key = Normalize(request.Key);
        if (await data.Permissions.Query.AnyAsync(permission => permission.Key == key, cancellationToken))
        {
            throw new ConflictException("Permission key already exists.");
        }

        var permission = new Permission
        {
            Key = key,
            Description = string.IsNullOrWhiteSpace(request.Description) ? key : request.Description.Trim(),
            IsSystem = false
        };
        await data.Permissions.AddAsync(permission, cancellationToken);
        await cache.RemoveAsync("permissions:catalog", cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        return Map(permission);
    }

    public async Task<PermissionResponse> UpdateAsync(Guid id, PermissionWriteRequest request, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var permission = await data.Permissions.Query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException("Permission was not found.");
        if (permission.IsSystem)
        {
            throw new ConflictException("System permissions cannot be renamed.");
        }

        var key = Normalize(request.Key);
        if (!string.Equals(permission.Key, key, StringComparison.Ordinal) &&
            await data.Permissions.Query.AnyAsync(item => item.Key == key && item.Id != permission.Id, cancellationToken))
        {
            throw new ConflictException("Permission key already exists.");
        }

        permission.Key = key;
        permission.Description = string.IsNullOrWhiteSpace(request.Description) ? key : request.Description.Trim();
        await cache.RemoveAsync("permissions:catalog", cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        return Map(permission);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await guard.EnsureMemberAsync(cancellationToken);
        var permission = await data.Permissions.Query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException("Permission was not found.");
        if (permission.IsSystem)
        {
            throw new ConflictException("System permissions cannot be deleted.");
        }

        data.Permissions.Remove(permission);
        await cache.RemoveAsync("permissions:catalog", cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
    }

    private static string Normalize(string key)
    {
        if (string.IsNullOrWhiteSpace(key) || !key.Contains('.'))
        {
            throw new DomainValidationException("Permission key must look like 'resource.action'.");
        }

        return key.Trim().ToLowerInvariant();
    }

    private static PermissionResponse Map(Permission permission) =>
        new(permission.Id, permission.Key, permission.Description, permission.IsSystem);
}

public sealed class NotificationService(ITaskWaveData data, OrganizationGuard guard)
{
    public async Task<IReadOnlyList<NotificationResponse>> ListMineAsync(CancellationToken cancellationToken)
    {
        var userId = guard.UserId;
        return await data.Notifications.Query
            .Where(notification => notification.UserId == userId && notification.Channel == Domain.Enums.NotificationChannel.InApp)
            .OrderByDescending(notification => notification.CreatedAt)
            .Take(100)
            .Select(notification => new NotificationResponse(notification.Id, notification.Title, notification.Body, notification.Channel, notification.IsRead, notification.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task MarkReadAsync(Guid id, CancellationToken cancellationToken)
    {
        var notification = await data.Notifications.Query.FirstOrDefaultAsync(item => item.Id == id && item.UserId == guard.UserId, cancellationToken)
            ?? throw new NotFoundException("Notification was not found.");
        notification.IsRead = true;
        notification.ReadAt = DateTimeOffset.UtcNow;
        await data.SaveChangesAsync(cancellationToken);
    }
}
