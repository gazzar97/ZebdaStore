using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Admin;

/// <summary>Builds <see cref="AdminProfile"/> and <see cref="AdminUserResponse"/> from the current DB state.</summary>
public static class AdminProfileBuilder
{
    public static async Task<AdminProfile> BuildProfileAsync(
        AdminUser admin,
        IAdminRoleRepository roles,
        IAdminUserRepository admins,
        CancellationToken cancellationToken)
    {
        var roleRows = await roles.GetByIdsAsync(admin.Roles.Select(r => r.RoleId).ToArray(), cancellationToken);
        var permissions = await admins.GetPermissionsAsync(admin.Id, cancellationToken);
        return new AdminProfile(
            admin.Id,
            admin.Email,
            admin.FullName,
            admin.MustChangePassword,
            roleRows.Select(r => r.Name).Order(StringComparer.Ordinal).ToArray(),
            Permissions.InCatalogueOrder(permissions));
    }

    public static AdminUserResponse ToResponse(AdminUser admin, IEnumerable<AdminRole> roles, DateTimeOffset now)
    {
        var assigned = admin.Roles.Select(r => r.RoleId).ToHashSet();
        return new AdminUserResponse(
            admin.Id,
            admin.Email,
            admin.FullName,
            admin.IsActive,
            admin.MustChangePassword,
            admin.IsLockedOut(now),
            admin.LastLoginAt?.UtcDateTime,
            roles.Where(r => assigned.Contains(r.Id)).OrderBy(r => r.Name, StringComparer.Ordinal).Select(r => new AdminRoleRef(r.Id, r.Name)).ToArray(),
            admin.CreatedAt.UtcDateTime);
    }

    public static RoleResponse ToResponse(AdminRole role, int userCount) =>
        new(role.Id, role.Name, role.Description, role.IsSystem, Permissions.InCatalogueOrder(role.PermissionKeys), userCount);
}
