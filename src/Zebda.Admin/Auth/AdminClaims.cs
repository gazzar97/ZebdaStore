using System.Globalization;
using System.Security.Claims;
using Zebda.ApiClient;

namespace Zebda.Admin.Auth;

/// <summary>Claims of the Admin cookie principal.</summary>
public static class AdminClaims
{
    public const string Subject = "sub";
    public const string Name = "name";
    public const string Email = "email";
    public const string SessionId = "sid";
    public const string MustChangePassword = "must_change_password";
    public const string Permission = "perm";

    public static ClaimsPrincipal CreatePrincipal(AdminProfile admin, string sessionId)
    {
        ArgumentNullException.ThrowIfNull(admin);

        var claims = new List<Claim>
        {
            new(Subject, admin.Id.ToString()),
            new(Name, admin.FullName),
            new(Email, admin.Email),
            new(SessionId, sessionId),
            new(MustChangePassword, admin.MustChangePassword ? "true" : "false"),
        };
        claims.AddRange(admin.Permissions.Select(p => new Claim(Permission, p)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, AdminAuthSetup.Scheme, Name, null));
    }

    /// <summary>The same principal with <c>must_change_password</c> cleared.</summary>
    public static ClaimsPrincipal WithoutPendingPasswordChange(ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var claims = user.Claims.Where(c => c.Type != MustChangePassword).Append(new Claim(MustChangePassword, "false"));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, AdminAuthSetup.Scheme, Name, null));
    }

    public static string? GetSessionId(this ClaimsPrincipal user) => user?.FindFirst(SessionId)?.Value;

    public static bool MustChangePasswordPending(this ClaimsPrincipal user) =>
        string.Equals(user?.FindFirst(MustChangePassword)?.Value, "true", StringComparison.Ordinal);

    public static bool HasPermission(this ClaimsPrincipal user, string permission) =>
        user?.HasClaim(Permission, permission) == true;

    public static string DisplayName(this ClaimsPrincipal user) =>
        user?.FindFirst(Name)?.Value ?? string.Empty;

    public static AdminSession ToSession(this AdminAuthResponse response, string sessionId)
    {
        ArgumentNullException.ThrowIfNull(response);

        return new AdminSession(
            sessionId,
            response.Admin.Id,
            response.AccessToken,
            response.AccessTokenExpiresAt,
            response.RefreshToken,
            response.RefreshTokenExpiresAt);
    }

    /// <summary>A new opaque cookie session id (the API's <c>sid</c> isn't exposed to the Admin app).</summary>
    public static string NewSessionId() => Guid.CreateVersion7().ToString("N", CultureInfo.InvariantCulture);
}
