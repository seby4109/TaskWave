using Hangfire;
using Hangfire.Dashboard;
using Microsoft.EntityFrameworkCore;
using Serilog;
using TaskWave.Application;
using TaskWave.Infrastructure;
using TaskWave.Infrastructure.Jobs;
using TaskWave.Persistence;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((context, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddApplication();
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHangfireServer();

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "TaskWave.Jobs" }));
app.MapHangfireDashboard("/hangfire", new DashboardOptions
{
    Authorization = [new AllowAnonymousDashboardFilter(app.Configuration.GetValue("Hangfire:AllowAnonymous", false))]
});

using (var scope = app.Services.CreateScope())
{
    if (app.Configuration.GetValue("ApplyMigrations", true))
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }

    RecurringJob.AddOrUpdate<AuditCleanupJob>("audit-cleanup", job => job.RunAsync(), Cron.Daily);
    RecurringJob.AddOrUpdate<NotificationJob>("notification-dispatch", job => job.RunAsync(), Cron.Minutely);
    RecurringJob.AddOrUpdate<ExpiredRefreshTokensCleanupJob>("refresh-token-cleanup", job => job.RunAsync(), Cron.Hourly);
}

app.Run();

internal sealed class AllowAnonymousDashboardFilter(bool allowAnonymous) : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context) => allowAnonymous || context.GetHttpContext().User.Identity?.IsAuthenticated == true;
}
