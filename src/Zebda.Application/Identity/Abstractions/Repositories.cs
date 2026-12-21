using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Abstractions;

/// <summary>Status and profile completion of a customer (one PK lookup per request).</summary>
public sealed record CustomerAccess(CustomerStatus Status, bool ProfileComplete);

/// <summary>Activity and pending password change of an admin (one PK lookup per request).</summary>
public sealed record AdminAccess(bool IsActive, bool MustChangePassword);

public interface ICustomerRepository
{
    void Add(Customer customer);

    Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>The customer's current <c>phone_e164</c> (no tracking, no lock); <c>null</c> for an unknown id.</summary>
    Task<string?> GetPhoneAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Customer with devices, by E.164 phone.</summary>
    Task<Customer?> GetByPhoneWithDevicesAsync(string phoneE164, CancellationToken cancellationToken);

    Task<Customer?> GetWithDevicesAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Locks the customer row (<c>FOR UPDATE</c>, needs a transaction) and loads the devices (<c>DELETE /me</c>, P1 F7).</summary>
    Task<Customer?> GetWithDevicesForUpdateAsync(Guid id, CancellationToken cancellationToken);

    Task<Customer?> GetWithAddressesAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Locks the customer row (<c>FOR UPDATE</c>, needs a transaction) and loads the addresses.</summary>
    Task<Customer?> GetWithAddressesForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Locks the customer row (<c>FOR UPDATE</c>, needs a transaction); no collections loaded.</summary>
    Task<Customer?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Locks the customer row by phone (<c>FOR UPDATE</c>, needs a transaction) and loads the devices.</summary>
    Task<Customer?> GetByPhoneWithDevicesForUpdateAsync(string phoneE164, CancellationToken cancellationToken);

    /// <summary>Whether a customer with this phone has a password (no tracking; tombstoned phones never match).</summary>
    Task<bool> HasPasswordByPhoneAsync(string phoneE164, CancellationToken cancellationToken);

    Task<CustomerAccess?> GetAccessAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Unsets the default flag of every address of the customer (run before saving a default move).</summary>
    Task ClearDefaultAddressAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>Clears <paramref name="fcmToken"/> from devices of other customers.</summary>
    Task ClearFcmTokenOfOtherCustomersAsync(string fcmToken, Guid customerId, CancellationToken cancellationToken);

    /// <summary>
    /// <c>UPDATE … SET fcm_token = NULL WHERE customer_id = @customerId AND device_id_hash = @deviceIdHash AND fcm_token IS NOT NULL</c>
    /// (logout, 06 §2.1, D-053); a missing device or token is a no-op.
    /// </summary>
    Task ClearFcmTokenOfDeviceAsync(Guid customerId, byte[] deviceIdHash, CancellationToken cancellationToken);

    /// <summary>
    /// <c>UPDATE … SET first_delivered_order_at = @deliveredAt WHERE id = @id AND first_delivered_order_at IS NULL</c> (05 §3.1;
    /// idempotent, never cleared).
    /// </summary>
    Task SetFirstDeliveredOrderAtAsync(Guid customerId, DateTimeOffset deliveredAt, CancellationToken cancellationToken);
}

public interface IOtpChallengeRepository
{
    void Add(OtpChallenge challenge);

    /// <summary><c>SELECT … FOR UPDATE</c> (needs a transaction).</summary>
    Task<OtpChallenge?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Creation times of the phone's challenges since <paramref name="since"/>, oldest first.</summary>
    Task<IReadOnlyList<DateTimeOffset>> GetCreatedSinceAsync(string phoneE164, DateTimeOffset since, CancellationToken cancellationToken);
}

public interface IRefreshTokenRepository
{
    void Add(RefreshToken token);

    /// <summary><c>SELECT … FOR UPDATE</c> by token hash (needs a transaction).</summary>
    Task<RefreshToken?> GetByHashForUpdateAsync(byte[] tokenHash, CancellationToken cancellationToken);

    Task RevokeFamilyAsync(Guid customerId, Guid familyId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>The app-instance id the family was issued for (revoked tokens included); <c>null</c> when the family is unknown.</summary>
    Task<string?> GetFamilyDeviceIdAsync(Guid customerId, Guid familyId, CancellationToken cancellationToken);

    Task RevokeAllAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Revokes every active refresh token of the customer except those of <paramref name="keepFamilyId"/> (D-055).</summary>
    Task RevokeOthersAsync(Guid customerId, Guid keepFamilyId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IAdminRefreshTokenRepository
{
    void Add(AdminRefreshToken token);

    Task<AdminRefreshToken?> GetByHashForUpdateAsync(byte[] tokenHash, CancellationToken cancellationToken);

    Task RevokeFamilyAsync(Guid adminUserId, Guid familyId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Revokes every session of the admin except <paramref name="exceptFamilyId"/>.</summary>
    Task RevokeAllAsync(Guid adminUserId, Guid? exceptFamilyId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IAdminUserRepository
{
    void Add(AdminUser adminUser);

    /// <summary>Admin with role assignments; <paramref name="forUpdate"/> locks the row (needs a transaction).</summary>
    Task<AdminUser?> GetByIdAsync(Guid id, bool forUpdate, CancellationToken cancellationToken);

    /// <summary>By lower-cased e-mail; <paramref name="forUpdate"/> locks the row (needs a transaction).</summary>
    Task<AdminUser?> GetByEmailAsync(string normalizedEmail, bool forUpdate, CancellationToken cancellationToken);

    Task<AdminAccess?> GetAccessAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken);

    Task<bool> AnyAsync(CancellationToken cancellationToken);

    /// <summary>Union of the permissions of the admin's roles.</summary>
    Task<IReadOnlyCollection<string>> GetPermissionsAsync(Guid adminUserId, CancellationToken cancellationToken);

    /// <summary>Number of active admins holding <c>admins.manage</c> through any role (as currently saved).</summary>
    Task<int> CountActiveManagersAsync(CancellationToken cancellationToken);

    uint GetVersion(AdminUser adminUser);

    /// <summary>Sets the row version the update must match (<c>If-Match</c>).</summary>
    void SetExpectedVersion(AdminUser adminUser, uint version);
}

public interface IAdminRoleRepository
{
    void Add(AdminRole role);

    void Remove(AdminRole role);

    Task<AdminRole?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminRole>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<AdminRole>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>Case-insensitive name check, optionally ignoring one role.</summary>
    Task<bool> NameExistsAsync(string name, Guid? exceptRoleId, CancellationToken cancellationToken);

    Task<int> CountUsersAsync(Guid roleId, CancellationToken cancellationToken);

    uint GetVersion(AdminRole role);

    void SetExpectedVersion(AdminRole role, uint version);
}
