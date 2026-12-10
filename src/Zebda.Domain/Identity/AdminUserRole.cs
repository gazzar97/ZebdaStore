using Zebda.Domain.Common;

namespace Zebda.Domain.Identity;

/// <summary>Assignment of an <see cref="AdminRole"/> to an <see cref="AdminUser"/> (<c>admin_user_roles</c>).</summary>
public sealed class AdminUserRole : IAuditable
{
    private AdminUserRole()
    {
    }

    internal AdminUserRole(Guid adminUserId, Guid roleId)
    {
        AdminUserId = adminUserId;
        RoleId = roleId;
    }

    public Guid AdminUserId { get; private set; }

    public Guid RoleId { get; private set; }
}
