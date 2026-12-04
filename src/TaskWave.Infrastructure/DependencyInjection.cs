using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;
using TaskWave.Application.Abstractions;
using TaskWave.Application.Services;
using TaskWave.Infrastructure.Jobs;
using TaskWave.Infrastructure.Providers;
using TaskWave.Infrastructure.Security;

namespace TaskWave.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PasswordHashingOptions>(configuration.GetSection(PasswordHashingOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<EncryptionOptions>(configuration.GetSection(EncryptionOptions.SectionName));
        services.Configure<RedisOptions>(options =>
        {
            options.ConnectionString = configuration.GetConnectionString("Redis") ?? options.ConnectionString;
        });
        services.Configure<MinioOptions>(configuration.GetSection(MinioOptions.SectionName));
        services.Configure<AttachmentOptions>(configuration.GetSection(AttachmentOptions.SectionName));
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.Configure<CaptchaOptions>(configuration.GetSection(CaptchaOptions.SectionName));

        var signingKey = configuration["Jwt:SigningKey"] ?? string.Empty;
        if (Encoding.UTF8.GetByteCount(signingKey) < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be at least 32 bytes.");
        }

        services.AddHttpContextAccessor();
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IEncryptionService, AesGcmEncryptionService>();
        services.AddSingleton<ICacheProvider, RedisCacheProvider>();
        services.AddSingleton<IStorageProvider, MinioStorageProvider>();
        services.AddSingleton<ISecretProvider, ConfigurationSecretProvider>();
        services.AddSingleton<ICaptchaProvider, HmacCaptchaProvider>();
        services.AddSingleton<IMetricsProvider, SystemMetricsProvider>();
        services.AddSingleton<IPaymentProvider, NotConfiguredPaymentProvider>();
        services.AddSingleton<IAIProvider, DisabledAiProvider>();
        services.AddScoped<ICommunicationProvider, EmailCommunicationProvider>();
        services.AddScoped<IFraudDetector, HeuristicFraudDetector>();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<IRequestMetadata, HttpRequestMetadata>();
        services.AddScoped<NotificationJob>();
        services.AddScoped<AuditCleanupJob>();
        services.AddScoped<ExpiredRefreshTokensCleanupJob>();

        var hangfireConnection = configuration.GetConnectionString("Hangfire")
            ?? configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException("A Hangfire connection string is required.");
        services.AddHangfire(config => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(options => options.UseNpgsqlConnection(hangfireConnection)));
        services.AddScoped<IBackgroundJobScheduler, HangfireJobScheduler>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = configuration["Jwt:Issuer"],
                    ValidateAudience = true,
                    ValidAudience = configuration["Jwt:Audience"],
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = ClaimTypes.NameIdentifier,
                    RoleClaimType = "permission"
                };
            });
        services.AddAuthorization();
        return services;
    }
}
