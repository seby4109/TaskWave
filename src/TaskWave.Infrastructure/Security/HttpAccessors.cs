using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using TaskWave.Application.Abstractions;

namespace TaskWave.Infrastructure.Security;

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public bool IsAuthenticated => accessor.HttpContext?.User.Identity?.IsAuthenticated == true;

    public Guid? UserId => Parse(ClaimTypes.NameIdentifier) ?? Parse("sub");

    public Guid? OrganizationId => Parse("org");

    public string? Email => accessor.HttpContext?.User.FindFirstValue(ClaimTypes.Email)
        ?? accessor.HttpContext?.User.FindFirstValue("email");

    public IReadOnlyCollection<string> Permissions =>
        accessor.HttpContext?.User.FindAll("permission").Select(claim => claim.Value).Distinct().ToArray()
        ?? [];

    private Guid? Parse(string claimType)
    {
        var value = accessor.HttpContext?.User.FindFirstValue(claimType);
        return Guid.TryParse(value, out var id) ? id : null;
    }
}

public sealed class HttpRequestMetadata(IHttpContextAccessor accessor) : IRequestMetadata
{
    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent => accessor.HttpContext?.Request.Headers.UserAgent.ToString();
}
