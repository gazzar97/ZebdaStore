using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>A staff account of the admin dashboard (<c>admin_users</c>).</summary>
public sealed class AdminUser : Entity, IAuditable
{
    private readonly List<AdminUserRole> _roles = [];

    private AdminUser()
    {
    }

    /// <summary>Stored lower-case.</summary>
    public string Email { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    /// <summary>ASP.NET Core Identity <c>PasswordHasher</c> format.</summary>
    [AuditIgnore]
    public string PasswordHash { get; private set; } = string.Empty;

    /// <summary>Reserved for TOTP 2FA (ADM-01, deferred).</summary>
    [AuditIgnore]
    public string? TotpSecretEncrypted { get; private set; }

    public bool MustChangePassword { get; private set; }

    public bool IsActive { get; private set; }

    public int FailedLoginCount { get; private set; }

    public DateTimeOffset? LockoutUntil { get; private set; }

    public DateTimeOffset? LastLoginAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<AdminUserRole> Roles => _roles;

    public static string NormalizeEmail(string email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    public static AdminUser Create(string email, string fullName, string passwordHash, bool mustChangePassword, DateTimeOffset now) =>
        new()
        {
            Email = NormalizeEmail(email),
            FullName = fullName.Trim(),
            PasswordHash = passwordHash,
            MustChangePassword = mustChangePassword,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
        };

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

    public void RecordSuccessfulLogin(DateTimeOffset now)
    {
        FailedLoginCount = 0;
        LockoutUntil = null;
        LastLoginAt = now;
    }

    public void SetPassword(string passwordHash, bool mustChangePassword, DateTimeOffset now)
    {
        PasswordHash = passwordHash;
        MustChangePassword = mustChangePassword;
        UpdatedAt = now;
    }

    /// <summary>Sets a one-time temporary password, forces a change at next login and clears any lockout.</summary>
    public void ResetPassword(string temporaryPasswordHash, DateTimeOffset now)
    {
        SetPassword(temporaryPasswordHash, mustChangePassword: true, now);
        FailedLoginCount = 0;
        LockoutUntil = null;
    }

    public void Rename(string fullName, DateTimeOffset now)
    {
        FullName = fullName.Trim();
        UpdatedAt = now;
    }

    public void Deactivate(DateTimeOffset now)
    {
        IsActive = false;
        UpdatedAt = now;
    }

    public void Activate(DateTimeOffset now)
    {
        IsActive = true;
        UpdatedAt = now;
    }

    /// <summary>Replaces the role set (missing roles added, others removed).</summary>
    public void AssignRoles(IEnumerable<Guid> roleIds, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(roleIds);

        var wanted = roleIds.ToHashSet();
        _roles.RemoveAll(r => !wanted.Contains(r.RoleId));
        foreach (var roleId in wanted.Where(id => _roles.All(r => r.RoleId != id)))
        {
            _roles.Add(new AdminUserRole(Id, roleId));
        }

        UpdatedAt = now;
    }

    /// <summary>Bumps <see cref="UpdatedAt"/> so the row (and its <c>ETag</c>) changes.</summary>
    public void Touch(DateTimeOffset now) => UpdatedAt = now;
}
