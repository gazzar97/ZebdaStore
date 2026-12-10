namespace Zebda.Application.Identity.Abstractions;

/// <summary>
/// Database constraint names (docs/05 §3.1) that handlers map to business errors when a race slips past a pre-check.
/// Matched by name so a future constraint on the same table is never mislabelled.
/// </summary>
public static class IdentityConstraints
{
    /// <summary>Unique e-mail of an admin user (stored lower-case).</summary>
    public const string AdminUserEmail = "ix_admin_users_email";

    /// <summary>Unique role name ignoring case (<c>lower(name)</c> expression index).</summary>
    public const string AdminRoleNameLower = "ux_admin_roles_name_lower";

    /// <summary><c>admin_user_roles.role_id</c> → <c>admin_roles</c> (ON DELETE RESTRICT).</summary>
    public const string AdminUserRoleRole = "fk_admin_user_roles_admin_roles_role_id";
}
