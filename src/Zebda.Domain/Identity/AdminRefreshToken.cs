using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>
/// An admin refresh token (<c>admin_refresh_tokens</c>): valid for the idle lifetime from its issue, capped by the
/// absolute session lifetime of the family.
/// </summary>
public sealed class AdminRefreshToken : Entity
{
    private AdminRefreshToken()
    {
    }

    public Guid AdminUserId { get; private set; }

    public Guid FamilyId { get; private set; }

    [AuditIgnore]
    public byte[] TokenHash { get; private set; } = [];

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset SessionExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public Guid? ReplacedById { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool WasRotated => ReplacedById is not null;

    /// <summary>Starts a new session (family) at login.</summary>
    public static AdminRefreshToken StartSession(Guid adminUserId, byte[] tokenHash, DateTimeOffset now, TimeSpan idleLifetime, TimeSpan sessionLifetime) =>
        Issue(adminUserId, Guid.CreateVersion7(), tokenHash, now, idleLifetime, now + sessionLifetime);

    public static AdminRefreshToken Issue(
        Guid adminUserId,
        Guid familyId,
        byte[] tokenHash,
        DateTimeOffset now,
        TimeSpan idleLifetime,
        DateTimeOffset sessionExpiresAt)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);

        var idleExpiry = now + idleLifetime;
        return new AdminRefreshToken
        {
            AdminUserId = adminUserId,
            FamilyId = familyId,
            TokenHash = tokenHash,
            CreatedAt = now,
            SessionExpiresAt = sessionExpiresAt,
            ExpiresAt = idleExpiry < sessionExpiresAt ? idleExpiry : sessionExpiresAt,
        };
    }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt && now < SessionExpiresAt;

    public AdminRefreshToken Rotate(byte[] newTokenHash, DateTimeOffset now, TimeSpan idleLifetime)
    {
        var next = Issue(AdminUserId, FamilyId, newTokenHash, now, idleLifetime, SessionExpiresAt);
        RevokedAt = now;
        ReplacedById = next.Id;
        return next;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
