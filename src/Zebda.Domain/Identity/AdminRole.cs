using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>An editable bundle of permissions (<c>admin_roles</c>). System roles keep their names; <c>SuperAdmin</c> keeps all permissions.</summary>
public sealed class AdminRole : Entity, IAuditable
{
    public const string SuperAdminName = "SuperAdmin";

    private readonly List<AdminRolePermission> _permissions = [];

    private AdminRole()
    {
    }

    public string Name { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public bool IsSystem { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyCollection<AdminRolePermission> Permissions => _permissions;

    public bool IsSuperAdmin => IsSystem && string.Equals(Name, SuperAdminName, StringComparison.Ordinal);

    public IReadOnlySet<string> PermissionKeys => _permissions.Select(p => p.Permission).ToHashSet(StringComparer.Ordinal);

    public static AdminRole Create(string name, string? description, IEnumerable<string> permissions, bool isSystem, DateTimeOffset now)
    {
        var role = new AdminRole
        {
            Name = name.Trim(),
            Description = NormalizeDescription(description),
            IsSystem = isSystem,
            CreatedAt = now,
            UpdatedAt = now,
        };
        role.SyncPermissions(permissions);
        return role;
    }

    /// <summary>Applies an edit; renaming a system role or changing <c>SuperAdmin</c>'s permissions → <c>admin.role_locked</c>.</summary>
    public Result Update(string name, string? description, IEnumerable<string> permissions, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(permissions);

        var newName = name.Trim();
        var newPermissions = permissions.ToHashSet(StringComparer.Ordinal);
        if (IsSystem && !string.Equals(newName, Name, StringComparison.Ordinal))
        {
            return IdentityErrors.RoleLocked;
        }

        if (IsSuperAdmin && !newPermissions.SetEquals(PermissionKeys))
        {
            return IdentityErrors.RoleLocked;
        }

        Name = newName;
        Description = NormalizeDescription(description);
        SyncPermissions(newPermissions);
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>System roles can't be deleted.</summary>
    public Result EnsureDeletable() => IsSystem ? IdentityErrors.RoleLocked : Result.Success();

    /// <summary>Replaces the permission set (used by seeding to keep <c>SuperAdmin</c> in sync with the catalogue).</summary>
    /// <returns><c>true</c> when the set changed.</returns>
    public bool SyncPermissions(IEnumerable<string> permissions)
    {
        ArgumentNullException.ThrowIfNull(permissions);

        var wanted = permissions.ToHashSet(StringComparer.Ordinal);
        var removed = _permissions.RemoveAll(p => !wanted.Contains(p.Permission));
        var toAdd = wanted.Where(key => _permissions.All(p => p.Permission != key)).ToList();
        foreach (var key in toAdd)
        {
            _permissions.Add(new AdminRolePermission(Id, key));
        }

        return removed > 0 || toAdd.Count > 0;
    }

    public void Touch(DateTimeOffset now) => UpdatedAt = now;

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}
