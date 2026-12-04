using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using TaskWave.Application.Abstractions;

namespace TaskWave.Infrastructure.Security;

public sealed class PasswordHashingOptions
{
    public const string SectionName = "PasswordHashing";

    public int MemorySizeKb { get; set; } = 19456;

    public int Iterations { get; set; } = 2;

    public int DegreeOfParallelism { get; set; } = 2;
}

public sealed class Argon2PasswordHasher(IOptions<PasswordHashingOptions> options) : IPasswordHasher
{
    public string Hash(string password)
    {
        var settings = options.Value;
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Derive(password, salt, settings);
        return $"$argon2id$v=19$m={settings.MemorySizeKb},t={settings.Iterations},p={settings.DegreeOfParallelism}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool Verify(string password, string passwordHash)
    {
        var parts = passwordHash.Split('$', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 5 || !string.Equals(parts[0], "argon2id", StringComparison.Ordinal))
        {
            return false;
        }

        var parameters = parts[2].Split(',');
        var memory = Read(parameters, "m");
        var iterations = Read(parameters, "t");
        var parallelism = Read(parameters, "p");
        var salt = Convert.FromBase64String(parts[3]);
        var expected = Convert.FromBase64String(parts[4]);
        var actual = Derive(password, salt, new PasswordHashingOptions
        {
            MemorySizeKb = memory,
            Iterations = iterations,
            DegreeOfParallelism = parallelism
        });
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private static byte[] Derive(string password, byte[] salt, PasswordHashingOptions settings)
    {
        using var argon = new Argon2id(Encoding.UTF8.GetBytes(password))
        {
            Salt = salt,
            MemorySize = settings.MemorySizeKb,
            Iterations = settings.Iterations,
            DegreeOfParallelism = settings.DegreeOfParallelism
        };
        return argon.GetBytes(32);
    }

    private static int Read(string[] parameters, string name)
    {
        var match = parameters.First(parameter => parameter.StartsWith(name + "=", StringComparison.Ordinal));
        return int.Parse(match[(name.Length + 1)..]);
    }
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "taskwave";

    public string Audience { get; set; } = "taskwave";

    public string SigningKey { get; set; } = string.Empty;

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 14;
}

public sealed class JwtTokenService(IOptions<JwtOptions> options) : ITokenService
{
    public int RefreshTokenDays => Math.Max(1, options.Value.RefreshTokenDays);

    public AccessToken IssueAccessToken(Guid userId, string email, string displayName, Guid organizationId, IReadOnlyCollection<string> permissions)
    {
        var settings = options.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey));
        var expires = DateTimeOffset.UtcNow.AddMinutes(Math.Max(1, settings.AccessTokenMinutes));
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(JwtRegisteredClaimNames.Email, email),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Name, displayName),
            new("org", organizationId.ToString())
        };
        claims.AddRange(permissions.Distinct(StringComparer.Ordinal).Select(permission => new Claim("permission", permission)));
        var token = new JwtSecurityToken(
            settings.Issuer,
            settings.Audience,
            claims,
            notBefore: DateTime.UtcNow,
            expires: expires.UtcDateTime,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public string IssueRefreshToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    public string HashRefreshToken(string refreshToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken));
        return Convert.ToHexString(hash);
    }
}

public sealed class EncryptionOptions
{
    public const string SectionName = "Encryption";

    public string Key { get; set; } = string.Empty;
}

public sealed class AesGcmEncryptionService : IEncryptionService
{
    private readonly byte[] _key;

    public AesGcmEncryptionService(IOptions<EncryptionOptions> options)
    {
        _key = Convert.FromBase64String(options.Value.Key);
        if (_key.Length != 32)
        {
            throw new InvalidOperationException("Encryption:Key must be a base64-encoded 32-byte key.");
        }
    }

    public string Encrypt(string plaintext)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plain = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(_key, 16);
        aes.Encrypt(nonce, plain, cipher, tag);
        var payload = new byte[nonce.Length + tag.Length + cipher.Length];
        Buffer.BlockCopy(nonce, 0, payload, 0, nonce.Length);
        Buffer.BlockCopy(tag, 0, payload, nonce.Length, tag.Length);
        Buffer.BlockCopy(cipher, 0, payload, nonce.Length + tag.Length, cipher.Length);
        return Convert.ToBase64String(payload);
    }

    public string Decrypt(string ciphertext)
    {
        var payload = Convert.FromBase64String(ciphertext);
        var nonce = payload[..12];
        var tag = payload[12..28];
        var cipher = payload[28..];
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(_key, 16);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }
}
