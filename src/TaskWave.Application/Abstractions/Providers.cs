using TaskWave.Domain.Enums;

namespace TaskWave.Application.Abstractions;

public interface IStorageProvider
{
    Task EnsureBucketAsync(string bucket, CancellationToken cancellationToken);

    Task UploadAsync(string bucket, string objectKey, Stream content, long size, string contentType, CancellationToken cancellationToken);

    Task<Stream> DownloadAsync(string bucket, string objectKey, CancellationToken cancellationToken);

    Task DeleteAsync(string bucket, string objectKey, CancellationToken cancellationToken);
}

public sealed record CommunicationMessage(
    NotificationChannel Channel,
    string Recipient,
    string Subject,
    string Body,
    string? TemplateKey,
    Guid? UserId);

public interface ICommunicationProvider
{
    Task SendAsync(CommunicationMessage message, CancellationToken cancellationToken);
}

public sealed record PaymentRequest(Guid OrganizationId, decimal Amount, string Currency, string Description);

public sealed record PaymentResult(bool Succeeded, string Provider, string? Reference, string Message);

public interface IPaymentProvider
{
    Task<PaymentResult> ChargeAsync(PaymentRequest request, CancellationToken cancellationToken);
}

public sealed record AiResult(bool Configured, string Provider, string Output);

public interface IAIProvider
{
    Task<AiResult> CompleteAsync(string prompt, CancellationToken cancellationToken);
}

public sealed class SearchHit
{
    public Guid EntityId { get; set; }

    public string Kind { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Snippet { get; set; } = string.Empty;
}

public interface ISearchProvider
{
    Task<IReadOnlyList<SearchHit>> SearchAsync(string query, Guid organizationId, int limit, CancellationToken cancellationToken);
}

public interface ICacheProvider
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken);

    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken cancellationToken);

    Task RemoveAsync(string key, CancellationToken cancellationToken);
}

public interface IBackgroundJobScheduler
{
    void EnqueueNotificationDispatch();

    void EnqueueAuditCleanup();

    void EnqueueExpiredRefreshTokenCleanup();
}

public interface ISecretProvider
{
    string? GetSecret(string name);
}

public interface ICaptchaProvider
{
    Task<bool> ValidateAsync(string? token, string action, CancellationToken cancellationToken);
}

public interface IMetricsProvider
{
    void RecordLogin(bool succeeded);

    void RecordWorkItemCreated();

    void RecordSearch(int hits);
}

public sealed record FraudDecision(bool Allowed, string Reason);

public interface IFraudDetector
{
    Task<FraudDecision> EvaluateLoginAsync(string email, string? ipAddress, CancellationToken cancellationToken);
}

public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string passwordHash);
}

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    AccessToken IssueAccessToken(Guid userId, string email, string displayName, Guid organizationId, IReadOnlyCollection<string> permissions);

    string IssueRefreshToken();

    string HashRefreshToken(string refreshToken);

    int RefreshTokenDays { get; }
}

public interface IEncryptionService
{
    string Encrypt(string plaintext);

    string Decrypt(string ciphertext);
}
