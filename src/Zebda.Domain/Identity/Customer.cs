using System.Globalization;
using System.Text.RegularExpressions;
using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>A customer account (aggregate root of addresses and devices).</summary>
public sealed partial class Customer : Entity, IAuditable
{
    public const int MaxAddresses = 20;

    public const string DeletedFullName = "عميل محذوف";

    public const string TombstonePrefix = "deleted:";

    public static readonly TimeSpan DeletionGracePeriod = TimeSpan.FromDays(30);

    private readonly List<CustomerAddress> _addresses = [];
    private readonly List<CustomerDevice> _devices = [];
    private readonly List<IDomainEvent> _domainEvents = [];

    private Customer()
    {
    }

    public string PhoneE164 { get; private set; } = string.Empty;

    public string? FullName { get; private set; }

    public string? Email { get; private set; }

    public CustomerStatus Status { get; private set; }

    /// <summary>Maintained from P4 (first <c>Delivered</c> order).</summary>
    public DateTimeOffset? FirstDeliveredOrderAt { get; private set; }

    public SignupChannel SignupChannel { get; private set; }

    public string? BlockedReason { get; private set; }

    public DateTimeOffset? DeletionRequestedAt { get; private set; }

    /// <summary><c>true</c> once the customer proved the phone with an OTP (D-055); never reset.</summary>
    public bool IsVerified { get; private set; }

    /// <summary>First successful OTP verification (kept on later verifications and on anonymisation).</summary>
    public DateTimeOffset? VerifiedAt { get; private set; }

    /// <summary>ASP.NET Core Identity <c>PasswordHasher</c> format; <c>null</c> until the customer creates a password (D-055).</summary>
    [AuditIgnore]
    public string? PasswordHash { get; private set; }

    public DateTimeOffset? PasswordSetAt { get; private set; }

    /// <summary>Consecutive wrong passwords since the last success or lockout.</summary>
    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? LockoutUntil { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<CustomerAddress> Addresses => _addresses;

    public IReadOnlyList<CustomerDevice> Devices => _devices;

    /// <summary>Events raised by this aggregate and not yet written to the outbox.</summary>
    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    public bool ProfileComplete => !string.IsNullOrWhiteSpace(FullName);

    /// <summary>Whether the customer can sign in with a password.</summary>
    public bool PasswordSet => PasswordHash is not null;

    public CustomerAddress? DefaultAddress => _addresses.FirstOrDefault(a => a.IsDefault);

    public static Customer Register(PhoneNumber phone, SignupChannel channel, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(phone);

        return new Customer
        {
            PhoneE164 = phone.E164,
            Status = CustomerStatus.Active,
            SignupChannel = channel,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>Trims the name and collapses inner whitespace.</summary>
    public static string NormalizeFullName(string? fullName) =>
        string.IsNullOrWhiteSpace(fullName) ? string.Empty : Whitespace().Replace(fullName.Trim(), " ");

    /// <summary>Trims and lower-cases the e-mail; empty becomes <c>null</c>.</summary>
    public static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

    public void UpdateProfile(string fullName, string? email, DateTimeOffset now)
    {
        FullName = NormalizeFullName(fullName);
        Email = NormalizeEmail(email);
        UpdatedAt = now;
    }

    /// <summary>Active → PendingDeletion (DELETE /me). Idempotent for a pending deletion.</summary>
    public Result RequestDeletion(DateTimeOffset now)
    {
        if (Status == CustomerStatus.PendingDeletion)
        {
            return Result.Success();
        }

        if (Status != CustomerStatus.Active)
        {
            return IdentityErrors.CustomerBlocked;
        }

        Status = CustomerStatus.PendingDeletion;
        DeletionRequestedAt = now;
        ClearPushTokens();
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>PendingDeletion → Active when the customer signs in again within the grace period (D-033).</summary>
    public bool ReactivateOnLogin(DateTimeOffset now)
    {
        if (Status != CustomerStatus.PendingDeletion)
        {
            return false;
        }

        Status = CustomerStatus.Active;
        DeletionRequestedAt = null;
        UpdatedAt = now;
        return true;
    }

    /// <summary>Records the first successful OTP verification; later calls change nothing (D-055).</summary>
    public void MarkVerified(DateTimeOffset now)
    {
        if (IsVerified)
        {
            return;
        }

        IsVerified = true;
        VerifiedAt = now;
        UpdatedAt = now;
    }

    /// <summary>Creates, resets or changes the password and clears any lockout.</summary>
    public void SetPassword(string passwordHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrEmpty(passwordHash);

        PasswordHash = passwordHash;
        PasswordSetAt = now;
        FailedLoginCount = 0;
        LockoutUntil = null;
        UpdatedAt = now;
    }

    /// <summary>Replaces the stored hash with an upgraded hash of the same password (keeps <see cref="PasswordSetAt"/>).</summary>
    public void RehashPassword(string passwordHash, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrEmpty(passwordHash);
        if (PasswordHash is null)
        {
            throw new InvalidOperationException("The customer has no password to re-hash.");
        }

        PasswordHash = passwordHash;
        UpdatedAt = now;
    }

    public bool IsLockedOut(DateTimeOffset now) => LockoutUntil is { } until && until > now;

    public TimeSpan RemainingLockout(DateTimeOffset now) =>
        IsLockedOut(now) ? LockoutUntil!.Value - now : TimeSpan.Zero;

    /// <summary>Counts a wrong password; the <paramref name="maxFailures"/>-th consecutive failure starts a lockout and resets the counter.</summary>
    /// <returns><c>true</c> when this failure started a lockout.</returns>
    public bool RecordFailedLogin(DateTimeOffset now, int maxFailures, TimeSpan lockout)
    {
        FailedLoginCount++;
        if (FailedLoginCount < maxFailures)
        {
            return false;
        }

        FailedLoginCount = 0;
        LockoutUntil = now + lockout;
        return true;
    }

    public void RecordSuccessfulLogin()
    {
        FailedLoginCount = 0;
        LockoutUntil = null;
    }

    /// <summary>
    /// PendingDeletion for at least <see cref="DeletionGracePeriod"/> → Deleted: tombstone phone, placeholder name,
    /// no e-mail, no password or lockout, no addresses or devices (verification is kept). Raises <see cref="CustomerAnonymized"/>.
    /// </summary>
    public bool Anonymize(DateTimeOffset now)
    {
        if (Status != CustomerStatus.PendingDeletion || DeletionRequestedAt is not { } requestedAt || requestedAt + DeletionGracePeriod > now)
        {
            return false;
        }

        PhoneE164 = Tombstone(Id);
        FullName = DeletedFullName;
        Email = null;
        BlockedReason = null;
        PasswordHash = null;
        PasswordSetAt = null;
        FailedLoginCount = 0;
        LockoutUntil = null;
        Status = CustomerStatus.Deleted;
        _addresses.Clear();
        _devices.Clear();
        UpdatedAt = now;
        _domainEvents.Add(new CustomerAnonymized(Id));
        return true;
    }

    public void ClearDomainEvents() => _domainEvents.Clear();

    /// <summary>
    /// <c>deleted:</c> + the customer id as a lower-case UUID (docs/05 §3.1). Unique, frees the number, and carries
    /// nothing derived from the phone (a hash of an Egyptian mobile number is reversible by enumeration).
    /// </summary>
    public static string Tombstone(Guid id) => TombstonePrefix + id.ToString("D", CultureInfo.InvariantCulture);

    public Result<CustomerAddress> AddAddress(AddressDetails details, bool makeDefault, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);

        if (_addresses.Count >= MaxAddresses)
        {
            return IdentityErrors.AddressLimitReached;
        }

        var address = new CustomerAddress(Id, details, isDefault: false, now);
        _addresses.Add(address);
        if (makeDefault || _addresses.Count == 1)
        {
            MakeDefault(address, now);
        }

        UpdatedAt = now;
        return address;
    }

    /// <summary>Updates an address; <paramref name="makeDefault"/> <c>true</c> moves the default, <c>false</c> on the default is ignored.</summary>
    public Result<CustomerAddress> UpdateAddress(Guid addressId, AddressDetails details, bool makeDefault, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(details);

        var address = _addresses.FirstOrDefault(a => a.Id == addressId);
        if (address is null)
        {
            return IdentityErrors.NotFound;
        }

        address.Update(details, now);
        if (makeDefault)
        {
            MakeDefault(address, now);
        }

        return address;
    }

    /// <summary>Removes an address; when it was the default, the most recently created remaining address becomes default.</summary>
    public Result RemoveAddress(Guid addressId, DateTimeOffset now)
    {
        var address = _addresses.FirstOrDefault(a => a.Id == addressId);
        if (address is null)
        {
            return IdentityErrors.NotFound;
        }

        _addresses.Remove(address);
        if (address.IsDefault)
        {
            address.IsDefault = false;
            var promoted = _addresses.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id).FirstOrDefault();
            if (promoted is not null)
            {
                MakeDefault(promoted, now);
            }
        }

        return Result.Success();
    }

    /// <summary>Upserts the device on sign-in (platform and last-seen only; the push token is kept).</summary>
    public CustomerDevice TouchDevice(byte[] deviceIdHash, DevicePlatform platform, DateTimeOffset now)
    {
        var device = FindOrAddDevice(deviceIdHash, platform, now);
        device.Platform = platform;
        device.LastSeenAt = now;
        return device;
    }

    /// <summary>Upserts the device with its push token (<c>PUT /me/devices/current</c>); <c>null</c> clears the token.</summary>
    public CustomerDevice RegisterDevice(byte[] deviceIdHash, DevicePlatform platform, string? fcmToken, DateTimeOffset now)
    {
        var device = TouchDevice(deviceIdHash, platform, now);
        device.FcmToken = string.IsNullOrWhiteSpace(fcmToken) ? null : fcmToken.Trim();
        return device;
    }

    public void ClearPushTokens()
    {
        foreach (var device in _devices)
        {
            device.FcmToken = null;
        }
    }

    private CustomerDevice FindOrAddDevice(byte[] deviceIdHash, DevicePlatform platform, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(deviceIdHash);

        var device = _devices.FirstOrDefault(d => d.DeviceIdHash.AsSpan().SequenceEqual(deviceIdHash));
        if (device is null)
        {
            device = new CustomerDevice(Id, deviceIdHash, platform, now);
            _devices.Add(device);
        }

        return device;
    }

    private void MakeDefault(CustomerAddress address, DateTimeOffset now)
    {
        foreach (var other in _addresses.Where(a => a.IsDefault && a != address))
        {
            other.IsDefault = false;
            other.UpdatedAt = now;
        }

        address.IsDefault = true;
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();
}
