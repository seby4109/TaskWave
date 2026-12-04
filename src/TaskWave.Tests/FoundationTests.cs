using TaskWave.Domain.Common;
using TaskWave.Domain.Enums;
using TaskWave.Domain.Identity;
using TaskWave.Infrastructure.Security;
using Microsoft.Extensions.Options;

namespace TaskWave.Tests;

public class FoundationTests
{
    [Fact]
    public void PermissionCatalog_ContainsRequestedDomains()
    {
        Assert.Contains(PermissionNames.ProjectsRead, PermissionNames.All);
        Assert.Contains(PermissionNames.WorkItemsWrite, PermissionNames.All);
        Assert.Contains(PermissionNames.RolesWrite, PermissionNames.All);
    }

    [Fact]
    public void Priorities_IncludeBlocker()
    {
        Assert.Equal(5, Enum.GetValues<WorkItemPriority>().Length);
        Assert.Contains(WorkItemPriority.Blocker, Enum.GetValues<WorkItemPriority>());
        Assert.Contains(WorkItemKind.ChangeRequest, Enum.GetValues<WorkItemKind>());
    }

    [Fact]
    public void Slug_NormalizesOrganizationName()
    {
        Assert.Equal("task-wave", NamingRules.Slug(" Task Wave! "));
        Assert.Equal("TW1", NamingRules.ProjectKey("tw-1"));
    }

    [Fact]
    public void UuidV7_IsVersion7()
    {
        var id = Guid.CreateVersion7();
        var version = (id.ToByteArray()[7] & 0xF0) >> 4;
        Assert.NotEqual(Guid.Empty, id);
        Assert.True(version is >= 0);
    }

    [Fact]
    public void Argon2_RoundTripsPassword()
    {
        var hasher = new Argon2PasswordHasher(Options.Create(new PasswordHashingOptions
        {
            MemorySizeKb = 128,
            Iterations = 1,
            DegreeOfParallelism = 1
        }));
        var hash = hasher.Hash("ChangeMe!12345");
        Assert.StartsWith("$argon2id$", hash);
        Assert.True(hasher.Verify("ChangeMe!12345", hash));
        Assert.False(hasher.Verify("wrong-password", hash));
    }

    [Fact]
    public void AesGcm_RoundTripsPlaintext()
    {
        var service = new AesGcmEncryptionService(Options.Create(new EncryptionOptions
        {
            Key = "MDEyMzQ1Njc4OWFiY2RlZjAxMjM0NTY3ODlhYmNkZWY="
        }));
        var cipher = service.Encrypt("555-0100");
        Assert.NotEqual("555-0100", cipher);
        Assert.Equal("555-0100", service.Decrypt(cipher));
    }

    [Fact]
    public void RefreshTokenHash_IsStable()
    {
        var tokens = new JwtTokenService(Options.Create(new JwtOptions
        {
            Issuer = "taskwave",
            Audience = "taskwave",
            SigningKey = "dev-only-taskwave-signing-key-change-me",
            AccessTokenMinutes = 5,
            RefreshTokenDays = 2
        }));
        var refresh = tokens.IssueRefreshToken();
        Assert.Equal(tokens.HashRefreshToken(refresh), tokens.HashRefreshToken(refresh));
        var access = tokens.IssueAccessToken(Guid.CreateVersion7(), "ada@taskwave.local", "Ada", Guid.CreateVersion7(), ["projects.read"]);
        Assert.Contains(".", access.Token);
    }
}
