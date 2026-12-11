using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>A customer refresh token (<c>refresh_tokens</c>); rotated on every use, reuse revokes the family.</summary>
public sealed class RefreshToken : Entity
{
    private RefreshToken()
    {
    }

    public Guid CustomerId { get; private set; }

    /// <summary>Rotation family; equals the access token's <c>sid</c> claim.</summary>
    public Guid FamilyId { get; private set; }

    /// <summary>SHA-256 of the opaque token.</summary>
    [AuditIgnore]
    public byte[] TokenHash { get; private set; } = [];

    public string DeviceId { get; private set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public Guid? ReplacedById { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>A rotated token presented again signals theft (reuse detection, AUTH-07).</summary>
    public bool WasRotated => ReplacedById is not null;

    public static RefreshToken Issue(Guid customerId, Guid familyId, byte[] tokenHash, string deviceId, DateTimeOffset now, TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);

        return new RefreshToken
        {
            CustomerId = customerId,
            FamilyId = familyId,
            TokenHash = tokenHash,
            DeviceId = deviceId,
            CreatedAt = now,
            ExpiresAt = now + lifetime,
        };
    }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    /// <summary>Revokes this token and issues its successor in the same family.</summary>
    public RefreshToken Rotate(byte[] newTokenHash, DateTimeOffset now, TimeSpan lifetime)
    {
        var next = Issue(CustomerId, FamilyId, newTokenHash, DeviceId, now, lifetime);
        RevokedAt = now;
        ReplacedById = next.Id;
        return next;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
