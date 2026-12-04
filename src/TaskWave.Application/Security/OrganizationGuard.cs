using Microsoft.EntityFrameworkCore;
using TaskWave.Application.Abstractions;
using TaskWave.Application.Common;

namespace TaskWave.Application.Security;

public sealed class OrganizationGuard(ITaskWaveData data, ICurrentUser currentUser)
{
    public Guid OrganizationId => currentUser.OrganizationId
        ?? throw new ForbiddenException("Organization context is missing from the access token.");

    public Guid UserId => currentUser.UserId
        ?? throw new UnauthorizedAppException("Authentication is required.");

    public async Task EnsureMemberAsync(CancellationToken cancellationToken)
    {
        var isMember = await data.OrganizationUsers.Query.AnyAsync(
            membership => membership.OrganizationId == OrganizationId && membership.UserId == UserId,
            cancellationToken);

        if (!isMember)
        {
            throw new ForbiddenException("You are not a member of this organization.");
        }
    }
}
