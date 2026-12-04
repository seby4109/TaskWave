using Microsoft.EntityFrameworkCore;
using TaskWave.Application.Abstractions;
using TaskWave.Application.Common;
using TaskWave.Application.Contracts;
using TaskWave.Domain.Audit;
using TaskWave.Domain.Common;
using TaskWave.Domain.Enums;
using TaskWave.Domain.Identity;

namespace TaskWave.Application.Services;

public sealed class AuthService(
    ITaskWaveData data,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    ICaptchaProvider captcha,
    IFraudDetector fraudDetector,
    IMetricsProvider metrics,
    IAuditContext audit,
    IRequestMetadata requestMetadata)
{
    public async Task<TokenResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken)
    {
        ValidateRegistration(request);
        if (!await captcha.ValidateAsync(request.CaptchaToken, "register", cancellationToken))
        {
            throw new DomainValidationException("Captcha validation failed.");
        }

        var email = request.Email.Trim();
        var normalized = NamingRules.NormalizeEmail(email);
        if (await data.Users.Query.AnyAsync(user => user.NormalizedEmail == normalized, cancellationToken))
        {
            throw new ConflictException("An account with that email already exists.");
        }

        var slug = NamingRules.Slug(request.OrganizationName);
        if (string.IsNullOrWhiteSpace(slug))
        {
            throw new DomainValidationException("Organization name must contain letters or digits.");
        }

        if (await data.Organizations.Query.AnyAsync(organization => organization.Slug == slug, cancellationToken))
        {
            throw new ConflictException("An organization with that name already exists.");
        }

        var user = new User
        {
            Email = email,
            NormalizedEmail = normalized,
            DisplayName = request.DisplayName.Trim(),
            PasswordHash = passwordHasher.Hash(request.Password),
            IsActive = true
        };
        var organization = new Organization
        {
            Name = request.OrganizationName.Trim(),
            Slug = slug
        };
        var permissions = await data.Permissions.Query.Where(permission => permission.IsSystem).ToListAsync(cancellationToken);
        if (permissions.Count == 0)
        {
            throw new AppException("Permission catalog has not been seeded.");
        }

        var role = new Role
        {
            OrganizationId = organization.Id,
            Name = "Admin",
            Description = "Organization administrator",
            IsSystem = true
        };
        var membership = new OrganizationUser
        {
            OrganizationId = organization.Id,
            UserId = user.Id,
            RoleId = role.Id
        };

        await data.Users.AddAsync(user, cancellationToken);
        await data.Organizations.AddAsync(organization, cancellationToken);
        await data.Roles.AddAsync(role, cancellationToken);
        foreach (var permission in permissions)
        {
            await data.RolePermissions.AddAsync(new RolePermission
            {
                RoleId = role.Id,
                PermissionId = permission.Id
            }, cancellationToken);
        }

        await data.OrganizationUsers.AddAsync(membership, cancellationToken);
        await data.UserConsents.AddAsync(new UserConsent
        {
            UserId = user.Id,
            ConsentType = "terms",
            Version = "1",
            Granted = true,
            GrantedAt = DateTimeOffset.UtcNow
        }, cancellationToken);

        var permissionKeys = permissions.Select(permission => permission.Key).Distinct().ToArray();
        var response = await IssueTokensAsync(user, organization.Id, permissionKeys, cancellationToken);
        await data.SecurityEvents.AddAsync(Security(SecurityEventType.RegisterSucceeded, user.Id, email, true, "Account registered."), cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        metrics.RecordLogin(true);
        return response;
    }

    public async Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            throw new DomainValidationException("Email and password are required.");
        }

        if (!await captcha.ValidateAsync(request.CaptchaToken, "login", cancellationToken))
        {
            throw new DomainValidationException("Captcha validation failed.");
        }

        var email = request.Email.Trim();
        var normalized = NamingRules.NormalizeEmail(email);
        var decision = await fraudDetector.EvaluateLoginAsync(normalized, requestMetadata.IpAddress, cancellationToken);
        if (!decision.Allowed)
        {
            await data.SecurityEvents.AddAsync(Security(SecurityEventType.LockedOut, null, email, false, decision.Reason), cancellationToken);
            await data.SaveChangesAsync(cancellationToken);
            metrics.RecordLogin(false);
            throw new UnauthorizedAppException("Sign-in is temporarily blocked.");
        }

        var user = await data.Users.Query.FirstOrDefaultAsync(candidate => candidate.NormalizedEmail == normalized, cancellationToken);
        if (user is null || !user.IsActive || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            await data.SecurityEvents.AddAsync(Security(SecurityEventType.LoginFailed, user?.Id, email, false, "Invalid credentials."), cancellationToken);
            await data.SaveChangesAsync(cancellationToken);
            metrics.RecordLogin(false);
            throw new UnauthorizedAppException("Invalid email or password.");
        }

        var membership = await ResolveMembershipAsync(user.Id, request.OrganizationId, cancellationToken);
        var permissionKeys = await LoadPermissionKeysAsync(membership.RoleId, cancellationToken);
        var response = await IssueTokensAsync(user, membership.OrganizationId, permissionKeys, cancellationToken);
        await data.SecurityEvents.AddAsync(Security(SecurityEventType.LoginSucceeded, user.Id, email, true, "Login succeeded."), cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        metrics.RecordLogin(true);
        return response;
    }

    public async Task<TokenResponse> RefreshAsync(RefreshRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            throw new UnauthorizedAppException("Refresh token is required.");
        }

        var hash = tokenService.HashRefreshToken(request.RefreshToken);
        var existing = await data.RefreshTokens.Query.FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);
        if (existing is null || existing.RevokedAt is not null || existing.ExpiresAt <= DateTimeOffset.UtcNow)
        {
            await data.SecurityEvents.AddAsync(Security(SecurityEventType.RefreshFailed, existing?.UserId, null, false, "Refresh token rejected."), cancellationToken);
            await data.SaveChangesAsync(cancellationToken);
            throw new UnauthorizedAppException("Refresh token is invalid.");
        }

        var user = await data.Users.Query.FirstOrDefaultAsync(candidate => candidate.Id == existing.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            throw new UnauthorizedAppException("Refresh token is invalid.");
        }

        var membership = await data.OrganizationUsers.Query
            .Where(item => item.UserId == user.Id)
            .OrderBy(item => item.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (membership is null)
        {
            throw new ForbiddenException("The account has no organization membership.");
        }

        var permissionKeys = await LoadPermissionKeysAsync(membership.RoleId, cancellationToken);
        existing.RevokedAt = DateTimeOffset.UtcNow;
        var response = await IssueTokensAsync(user, membership.OrganizationId, permissionKeys, cancellationToken);
        existing.ReplacedByTokenId = await data.RefreshTokens.Query
            .Where(token => token.UserId == user.Id && token.RevokedAt == null && token.Id != existing.Id)
            .OrderByDescending(token => token.CreatedAt)
            .Select(token => (Guid?)token.Id)
            .FirstOrDefaultAsync(cancellationToken);
        await data.SecurityEvents.AddAsync(Security(SecurityEventType.RefreshSucceeded, user.Id, user.Email, true, "Refresh token rotated."), cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
        return response;
    }

    public async Task LogoutAsync(LogoutRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return;
        }

        var hash = tokenService.HashRefreshToken(request.RefreshToken);
        var existing = await data.RefreshTokens.Query.FirstOrDefaultAsync(token => token.TokenHash == hash, cancellationToken);
        if (existing is null || existing.RevokedAt is not null)
        {
            return;
        }

        existing.RevokedAt = DateTimeOffset.UtcNow;
        await data.SecurityEvents.AddAsync(Security(SecurityEventType.Logout, existing.UserId, null, true, "Refresh token revoked."), cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
    }

    private async Task<TokenResponse> IssueTokensAsync(User user, Guid organizationId, IReadOnlyCollection<string> permissions, CancellationToken cancellationToken)
    {
        var access = tokenService.IssueAccessToken(user.Id, user.Email, user.DisplayName, organizationId, permissions);
        var refresh = tokenService.IssueRefreshToken();
        await data.RefreshTokens.AddAsync(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = tokenService.HashRefreshToken(refresh),
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(tokenService.RefreshTokenDays),
            CreatedByIp = requestMetadata.IpAddress
        }, cancellationToken);

        return new TokenResponse(
            access.Token,
            refresh,
            access.ExpiresAt,
            user.Id,
            organizationId,
            user.DisplayName,
            user.Email,
            permissions.OrderBy(permission => permission).ToArray());
    }

    private async Task<OrganizationUser> ResolveMembershipAsync(Guid userId, Guid? organizationId, CancellationToken cancellationToken)
    {
        var query = data.OrganizationUsers.Query.Where(membership => membership.UserId == userId);
        if (organizationId is Guid requested)
        {
            query = query.Where(membership => membership.OrganizationId == requested);
        }

        var membership = await query.OrderBy(item => item.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        if (membership is null)
        {
            throw new ForbiddenException("The account has no organization membership.");
        }

        return membership;
    }

    private async Task<string[]> LoadPermissionKeysAsync(Guid roleId, CancellationToken cancellationToken)
    {
        return await (
            from link in data.RolePermissions.Query
            join permission in data.Permissions.Query on link.PermissionId equals permission.Id
            where link.RoleId == roleId
            select permission.Key).Distinct().ToArrayAsync(cancellationToken);
    }

    private SecurityEvent Security(SecurityEventType type, Guid? userId, string? email, bool succeeded, string details) =>
        new()
        {
            EventType = type,
            UserId = userId,
            Email = email,
            IpAddress = requestMetadata.IpAddress,
            Succeeded = succeeded,
            Details = details,
            CorrelationId = string.IsNullOrWhiteSpace(audit.CorrelationId) ? Guid.CreateVersion7().ToString() : audit.CorrelationId,
            TraceId = audit.TraceId,
            CausationId = audit.CausationId
        };

    private static void ValidateRegistration(RegisterRequest request)
    {
        if (!request.AcceptTerms)
        {
            throw new DomainValidationException("Terms must be accepted.");
        }

        if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@'))
        {
            throw new DomainValidationException("A valid email is required.");
        }

        if (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Trim().Length < 2)
        {
            throw new DomainValidationException("Display name must be at least 2 characters.");
        }

        if (string.IsNullOrWhiteSpace(request.OrganizationName))
        {
            throw new DomainValidationException("Organization name is required.");
        }

        ValidatePassword(request.Password);
    }

    public static void ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12 || password.Length > 128)
        {
            throw new DomainValidationException("Password must be between 12 and 128 characters.");
        }

        if (!password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit))
        {
            throw new DomainValidationException("Password must include upper, lower, and numeric characters.");
        }
    }
}
