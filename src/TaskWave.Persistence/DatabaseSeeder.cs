using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskWave.Application.Abstractions;
using TaskWave.Application.Services;
using TaskWave.Domain.Enums;
using TaskWave.Domain.Identity;
using TaskWave.Domain.Notifications;

namespace TaskWave.Persistence;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var configuration = services.GetRequiredService<IConfiguration>();
        foreach (var key in PermissionNames.All)
        {
            if (!await db.Permissions.AnyAsync(permission => permission.Key == key, cancellationToken))
            {
                db.Permissions.Add(new Permission
                {
                    Key = key,
                    Description = key,
                    IsSystem = true
                });
            }
        }

        await EnsureTemplateAsync(db, "workitem.assigned", NotificationChannel.Email, "Work item assigned", "You were assigned: {{body}}", cancellationToken);
        await EnsureTemplateAsync(db, "workitem.assigned", NotificationChannel.InApp, "Work item assigned", "{{body}}", cancellationToken);
        await EnsureTemplateAsync(db, "workitem.comment", NotificationChannel.InApp, "New comment", "{{body}}", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        if (!configuration.GetValue("Seed:DemoData", false) || await db.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        var auth = services.GetRequiredService<AuthService>();
        await auth.RegisterAsync(new Application.Contracts.RegisterRequest(
            configuration["Seed:AdminEmail"] ?? "admin@taskwave.local",
            configuration["Seed:AdminPassword"] ?? "ChangeMe!12345",
            "TaskWave Admin",
            configuration["Seed:OrganizationName"] ?? "TaskWave",
            true,
            null), cancellationToken);
    }

    private static async Task EnsureTemplateAsync(AppDbContext db, string key, NotificationChannel channel, string subject, string body, CancellationToken cancellationToken)
    {
        if (await db.NotificationTemplates.AnyAsync(template => template.Key == key && template.Channel == channel, cancellationToken))
        {
            return;
        }

        db.NotificationTemplates.Add(new NotificationTemplate
        {
            Key = key,
            Channel = channel,
            Subject = subject,
            Body = body
        });
    }
}
