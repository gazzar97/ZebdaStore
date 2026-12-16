using Zebda.Application.Abstractions;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Contracts;

/// <summary>
/// The admin PII rule of 06 §3.3 (D-054), shared by every admin view of orders and customers: without
/// <c>customers.pii</c> phones are masked as in the OTP response (<c>+20 100 ••• 4567</c>), e-mail is <c>null</c> and
/// addresses keep only label, governorate and area. Anonymised values (tombstone phone) are returned as they are.
/// </summary>
public sealed class PiiMasking(ICurrentActor actor)
{
    /// <summary>What an unparseable phone is shown as without <c>customers.pii</c> (never the raw value).</summary>
    public const string UnknownMaskedPhone = "•••";

    /// <summary>Whether the caller sees phones, e-mails and full addresses.</summary>
    public bool CanSeePii => actor.HasPermission(Permissions.CustomersPii);

    /// <summary>The E.164 phone, or its mask without <c>customers.pii</c>; a tombstone is returned unchanged.</summary>
    public string Phone(string phoneE164) => CanSeePii ? phoneE164 : Mask(phoneE164);

    public string? Email(string? email) => CanSeePii ? email : null;

    /// <summary>The 06 §3.3 phone mask; tombstones (<c>deleted:…</c>) unchanged.</summary>
    public static string Mask(string phoneE164)
    {
        ArgumentNullException.ThrowIfNull(phoneE164);
        if (phoneE164.StartsWith(Customer.TombstonePrefix, StringComparison.Ordinal))
        {
            return phoneE164;
        }

        var parsed = PhoneNumber.Parse(phoneE164);
        return parsed.IsSuccess ? parsed.Value.Masked : UnknownMaskedPhone;
    }

    /// <summary>Whether <paramref name="value"/> is shown as an Egyptian mobile number (for search: <c>q</c> in any accepted format).</summary>
    public static string? TryNormalizePhone(string? value)
    {
        var parsed = PhoneNumber.Parse(value);
        return parsed.IsSuccess ? parsed.Value.E164 : null;
    }
}
