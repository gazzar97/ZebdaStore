using System.Security.Cryptography;
using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>A one-time code sent by SMS (<c>otp_challenges</c>); only the HMAC of the code is stored.</summary>
public sealed class OtpChallenge : Entity
{
    private OtpChallenge()
    {
    }

    public string PhoneE164 { get; private set; } = string.Empty;

    /// <summary>HMAC-SHA256 of the code with the server pepper.</summary>
    [AuditIgnore]
    public byte[] CodeHash { get; private set; } = [];

    public DateTimeOffset ExpiresAt { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset? ConsumedAt { get; private set; }

    public string? RequestIp { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static OtpChallenge Create(PhoneNumber phone, byte[] codeHash, DateTimeOffset now, TimeSpan ttl, string? requestIp)
    {
        ArgumentNullException.ThrowIfNull(phone);
        ArgumentNullException.ThrowIfNull(codeHash);

        return new OtpChallenge
        {
            PhoneE164 = phone.E164,
            CodeHash = codeHash,
            CreatedAt = now,
            ExpiresAt = now + ttl,
            RequestIp = requestIp,
        };
    }

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>
    /// Checks a candidate code hash. Order: consumed/expired → <c>auth.otp_expired</c>; attempts used up →
    /// <c>auth.otp_too_many_attempts</c>; mismatch (fixed-time compare) → attempt counted and
    /// <c>auth.otp_invalid</c>; match → consumed.
    /// </summary>
    public Result Verify(ReadOnlySpan<byte> candidateHash, DateTimeOffset now, int maxAttempts)
    {
        if (ConsumedAt is not null || IsExpired(now))
        {
            return IdentityErrors.OtpExpired;
        }

        if (Attempts >= maxAttempts)
        {
            return IdentityErrors.OtpTooManyAttempts;
        }

        if (!CryptographicOperations.FixedTimeEquals(CodeHash, candidateHash))
        {
            Attempts++;
            return IdentityErrors.OtpInvalid;
        }

        ConsumedAt = now;
        return Result.Success();
    }
}
