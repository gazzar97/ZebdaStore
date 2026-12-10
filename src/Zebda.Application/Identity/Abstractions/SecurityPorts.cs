namespace Zebda.Application.Identity.Abstractions;

/// <summary>Generates 6-digit OTP codes (cryptographically random).</summary>
public interface IOtpCodeGenerator
{
    string Generate();
}

/// <summary>HMAC-SHA256 of an OTP code with the server pepper.</summary>
public interface IOtpHasher
{
    byte[] Hash(string code);
}

/// <summary>SHA-256 of opaque values (refresh tokens, device ids).</summary>
public interface ITokenHasher
{
    byte[] Hash(string value);
}

/// <summary>Opaque refresh tokens: 32 random bytes, base64url.</summary>
public interface IRefreshTokenGenerator
{
    string Generate();
}

/// <summary>A signed access token and its expiry.</summary>
public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>Issues ES256 access tokens (docs/04 §4.8).</summary>
public interface IAccessTokenIssuer
{
    AccessToken IssueCustomer(Guid customerId, Guid sessionId);

    AccessToken IssueAdmin(Guid adminUserId, Guid sessionId, IReadOnlyCollection<string> permissions);
}

public enum PasswordCheck
{
    Failed,
    Success,
    SuccessRehashNeeded,
}

/// <summary>Admin password hashing (Infrastructure wraps ASP.NET Core Identity's <c>PasswordHasher</c>).</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    PasswordCheck Verify(string passwordHash, string password);
}

/// <summary>Serialises work per phone number for the current transaction (<c>pg_advisory_xact_lock</c>).</summary>
public interface IPhoneLock
{
    Task LockAsync(string phoneE164, CancellationToken cancellationToken);
}

/// <summary>Serialises changes that can affect who holds <c>admins.manage</c> (transaction-scoped).</summary>
public interface IAdminManagersLock
{
    Task LockAsync(CancellationToken cancellationToken);
}
