using Zebda.Application.Common.Paging;

namespace Zebda.Application.Identity.Admin;

/// <param name="TotpCode">Reserved for TOTP 2FA (ignored until enrolment exists).</param>
public sealed record AdminLoginRequest(string Email, string Password, string? TotpCode = null);

public sealed record AdminRefreshRequest(string RefreshToken);

/// <summary>The signed-in admin (login/refresh response and <c>GET /admin/me</c>).</summary>
public sealed record AdminProfile(
    Guid Id,
    string Email,
    string FullName,
    bool MustChangePassword,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions);

public sealed record AdminAuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    AdminProfile Admin);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record AdminRoleRef(Guid Id, string Name);

public sealed record AdminUserResponse(
    Guid Id,
    string Email,
    string FullName,
    bool IsActive,
    bool MustChangePassword,
    bool IsLockedOut,
    DateTime? LastLoginAt,
    IReadOnlyList<AdminRoleRef> Roles,
    DateTime CreatedAt);

public sealed record CreateAdminUserRequest(string Email, string FullName, IReadOnlyList<Guid> RoleIds);

/// <summary>The created user and its one-time temporary password (never shown again).</summary>
public sealed record CreateAdminUserResponse(AdminUserResponse AdminUser, string TemporaryPassword);

public sealed record UpdateAdminUserRequest(string FullName, IReadOnlyList<Guid> RoleIds, bool IsActive);

public sealed record TemporaryPasswordResponse(string TemporaryPassword);

public sealed record RoleResponse(
    Guid Id,
    string Name,
    string? Description,
    bool IsSystem,
    IReadOnlyList<string> Permissions,
    int UserCount);

public sealed record RoleRequest(string Name, IReadOnlyList<string> Permissions, string? Description = null);

public sealed record PermissionResponse(string Key, string Group, string Description);

public sealed record AdminLogoutCommand(Guid AdminUserId, Guid SessionId);

public sealed record GetAdminMeQuery(Guid AdminUserId);

public sealed record ChangeAdminPasswordCommand(Guid AdminUserId, Guid SessionId, ChangePasswordRequest Request);

/// <summary><c>GET /admin/admin-users</c> query string (<c>q</c> matches e-mail or name).</summary>
public sealed record ListAdminUsersQuery(string? Q = null, bool? IsActive = null, int Page = 1, int PageSize = Paging.DefaultPageSize);

public sealed record GetAdminUserQuery(Guid Id);

public sealed record UpdateAdminUserCommand(Guid Id, uint ExpectedVersion, UpdateAdminUserRequest Request);

public sealed record DeactivateAdminUserCommand(Guid Id);

public sealed record ResetAdminUserPasswordCommand(Guid Id);

public sealed record ListRolesQuery;

public sealed record GetRoleQuery(Guid Id);

public sealed record UpdateRoleCommand(Guid Id, uint ExpectedVersion, RoleRequest Request);

public sealed record DeleteRoleCommand(Guid Id);

public sealed record ListPermissionsQuery;
