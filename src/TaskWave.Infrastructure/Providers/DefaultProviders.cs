using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using StackExchange.Redis;
using TaskWave.Application.Abstractions;
using TaskWave.Domain.Enums;
using TaskWave.Domain.Notifications;

namespace TaskWave.Infrastructure.Providers;

public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    public string ConnectionString { get; set; } = "localhost:6379,abortConnect=false";
}

public sealed class RedisCacheProvider : ICacheProvider, IDisposable
{
    private readonly ILogger<RedisCacheProvider> _logger;
    private readonly ConnectionMultiplexer _connection;

    public RedisCacheProvider(IOptions<RedisOptions> options, ILogger<RedisCacheProvider> logger)
    {
        _logger = logger;
        _connection = ConnectionMultiplexer.Connect(options.Value.ConnectionString);
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken)
    {
        try
        {
            var value = await _connection.GetDatabase().StringGetAsync(key);
            if (value.IsNullOrEmpty)
            {
                return default;
            }

            return JsonSerializer.Deserialize<T>(value.ToString());
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Cache read failed for {CacheKey}", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken)
    {
        try
        {
            var payload = JsonSerializer.Serialize(value);
            await _connection.GetDatabase().StringSetAsync(key, payload, ttl);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Cache write failed for {CacheKey}", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await _connection.GetDatabase().KeyDeleteAsync(key);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Cache delete failed for {CacheKey}", key);
        }
    }

    public void Dispose() => _connection.Dispose();
}

public sealed class MinioOptions
{
    public const string SectionName = "Minio";

    public string Endpoint { get; set; } = "localhost:9000";

    public string AccessKey { get; set; } = "minioadmin";

    public string SecretKey { get; set; } = "minioadmin";

    public bool UseSsl { get; set; }

    public string Bucket { get; set; } = "taskwave";
}

public sealed class MinioStorageProvider : IStorageProvider
{
    private readonly IMinioClient _client;

    public MinioStorageProvider(IOptions<MinioOptions> options)
    {
        var settings = options.Value;
        _client = new MinioClient()
            .WithEndpoint(settings.Endpoint)
            .WithCredentials(settings.AccessKey, settings.SecretKey)
            .WithSSL(settings.UseSsl)
            .Build();
    }

    public async Task EnsureBucketAsync(string bucket, CancellationToken cancellationToken)
    {
        var exists = await _client.BucketExistsAsync(new BucketExistsArgs().WithBucket(bucket), cancellationToken);
        if (!exists)
        {
            await _client.MakeBucketAsync(new MakeBucketArgs().WithBucket(bucket), cancellationToken);
        }
    }

    public Task UploadAsync(string bucket, string objectKey, Stream content, long size, string contentType, CancellationToken cancellationToken) =>
        _client.PutObjectAsync(new PutObjectArgs()
            .WithBucket(bucket)
            .WithObject(objectKey)
            .WithStreamData(content)
            .WithObjectSize(size)
            .WithContentType(contentType), cancellationToken);

    public async Task<Stream> DownloadAsync(string bucket, string objectKey, CancellationToken cancellationToken)
    {
        var memory = new MemoryStream();
        await _client.GetObjectAsync(new GetObjectArgs()
            .WithBucket(bucket)
            .WithObject(objectKey)
            .WithCallbackStream(stream => stream.CopyTo(memory)), cancellationToken);
        memory.Position = 0;
        return memory;
    }

    public Task DeleteAsync(string bucket, string objectKey, CancellationToken cancellationToken) =>
        _client.RemoveObjectAsync(new RemoveObjectArgs().WithBucket(bucket).WithObject(objectKey), cancellationToken);
}

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string? Host { get; set; }

    public int Port { get; set; } = 25;

    public string? Username { get; set; }

    public string? Password { get; set; }

    public string From { get; set; } = "taskwave@localhost";

    public bool EnableSsl { get; set; }
}

public sealed class EmailCommunicationProvider(ITaskWaveData data, IAuditContext audit, IOptions<SmtpOptions> options, ILogger<EmailCommunicationProvider> logger) : ICommunicationProvider
{
    public async Task SendAsync(CommunicationMessage message, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var status = DeliveryStatus.Skipped;
        string? error = null;
        if (message.Channel == NotificationChannel.Email && !string.IsNullOrWhiteSpace(settings.Host))
        {
            try
            {
                using var client = new SmtpClient(settings.Host, settings.Port) { EnableSsl = settings.EnableSsl };
                if (!string.IsNullOrWhiteSpace(settings.Username))
                {
                    client.Credentials = new NetworkCredential(settings.Username, settings.Password);
                }

                using var mail = new MailMessage(settings.From, message.Recipient, message.Subject, message.Body);
                await client.SendMailAsync(mail, cancellationToken);
                status = DeliveryStatus.Sent;
            }
            catch (Exception exception)
            {
                status = DeliveryStatus.Failed;
                error = exception.Message;
                logger.LogWarning(exception, "Email delivery failed for {Recipient}", message.Recipient);
            }
        }
        else if (message.Channel == NotificationChannel.InApp)
        {
            status = DeliveryStatus.Sent;
        }
        else
        {
            logger.LogInformation("Email channel is not configured. Message for {Recipient} was recorded only.", message.Recipient);
        }

        await data.CommunicationLogs.AddAsync(new CommunicationLog
        {
            Channel = message.Channel,
            Recipient = message.Recipient,
            TemplateKey = message.TemplateKey,
            Status = status,
            Payload = message.Body,
            Error = error,
            CorrelationId = string.IsNullOrWhiteSpace(audit.CorrelationId) ? Guid.CreateVersion7().ToString() : audit.CorrelationId
        }, cancellationToken);
        await data.SaveChangesAsync(cancellationToken);
    }
}

public sealed class NotConfiguredPaymentProvider : IPaymentProvider
{
    public Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(new PaymentResult(false, "none", null, "No payment provider is configured."));
}

public sealed class DisabledAiProvider : IAIProvider
{
    public Task<AiResult> CompleteAsync(string prompt, CancellationToken cancellationToken) =>
        Task.FromResult(new AiResult(false, "none", "AI provider is not configured."));
}

public sealed class ConfigurationSecretProvider(IConfiguration configuration) : ISecretProvider
{
    public string? GetSecret(string name) => configuration[$"Secrets:{name}"] ?? configuration[name];
}

public sealed class CaptchaOptions
{
    public const string SectionName = "Captcha";

    public bool Enabled { get; set; }

    public string Secret { get; set; } = string.Empty;
}

public sealed class HmacCaptchaProvider(IOptions<CaptchaOptions> options) : ICaptchaProvider
{
    public Task<bool> ValidateAsync(string? token, string action, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            return Task.FromResult(true);
        }

        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(settings.Secret))
        {
            return Task.FromResult(false);
        }

        var parts = token.Split('|');
        if (parts.Length != 3 || !string.Equals(parts[1], action, StringComparison.Ordinal))
        {
            return Task.FromResult(false);
        }

        if (!long.TryParse(parts[0], out var unix) || Math.Abs(DateTimeOffset.UtcNow.ToUnixTimeSeconds() - unix) > 300)
        {
            return Task.FromResult(false);
        }

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(settings.Secret));
        var expected = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{parts[0]}|{parts[1]}")));
        var valid = CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(parts[2].ToUpperInvariant()));
        return Task.FromResult(valid);
    }
}

public sealed class SystemMetricsProvider : IMetricsProvider
{
    private readonly Counter<long> _logins;
    private readonly Counter<long> _workItems;
    private readonly Histogram<int> _searchHits;

    public SystemMetricsProvider(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create("TaskWave");
        _logins = meter.CreateCounter<long>("taskwave.logins");
        _workItems = meter.CreateCounter<long>("taskwave.work_items.created");
        _searchHits = meter.CreateHistogram<int>("taskwave.search.hits");
    }

    public void RecordLogin(bool succeeded) => _logins.Add(1, new KeyValuePair<string, object?>("succeeded", succeeded));

    public void RecordWorkItemCreated() => _workItems.Add(1);

    public void RecordSearch(int hits) => _searchHits.Record(hits);
}

public sealed class HeuristicFraudDetector(ITaskWaveData data) : IFraudDetector
{
    public async Task<FraudDecision> EvaluateLoginAsync(string email, string? ipAddress, CancellationToken cancellationToken)
    {
        var since = DateTimeOffset.UtcNow.AddMinutes(-15);
        var failures = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
            data.SecurityEvents.Query.Where(securityEvent =>
                securityEvent.Email == email &&
                !securityEvent.Succeeded &&
                securityEvent.CreatedAt >= since),
            cancellationToken);
        if (failures >= 8)
        {
            return new FraudDecision(false, "Too many failed sign-in attempts.");
        }

        return new FraudDecision(true, "Allowed");
    }
}
