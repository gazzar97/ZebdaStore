using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>A permission key granted by an <see cref="AdminRole"/> (<c>admin_role_permissions</c>).</summary>
public sealed class AdminRolePermission : IAuditable
{
    private AdminRolePermission()
    {
    }

    internal AdminRolePermission(Guid roleId, string permission)
    {
        RoleId = roleId;
        Permission = permission;
    }

    public Guid RoleId { get; private set; }

    public string Permission { get; private set; } = string.Empty;
}
