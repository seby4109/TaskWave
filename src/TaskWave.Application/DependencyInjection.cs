using Microsoft.Extensions.DependencyInjection;
using TaskWave.Application.Abstractions;
using TaskWave.Application.Security;
using TaskWave.Application.Services;

namespace TaskWave.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<IAuditContext, RequestAuditContext>();
        services.AddScoped<OrganizationGuard>();
        services.AddScoped<AuthService>();
        services.AddScoped<OrganizationService>();
        services.AddScoped<ProjectService>();
        services.AddScoped<WorkItemService>();
        services.AddScoped<CommentService>();
        services.AddScoped<AttachmentService>();
        services.AddScoped<UserAdminService>();
        services.AddScoped<RoleAdminService>();
        services.AddScoped<PermissionAdminService>();
        services.AddScoped<NotificationService>();
        return services;
    }
}
