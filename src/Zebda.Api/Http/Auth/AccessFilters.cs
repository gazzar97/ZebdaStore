using System.Globalization;
using System.Security.Claims;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;

namespace Zebda.Api.Http.Auth;

/// <summary>Marks an endpoint as secured by a bearer scheme (used by the OpenAPI security transformer).</summary>
public sealed record BearerSchemeMetadata(string Scheme);

/// <summary>
/// Endpoint conventions for every module's customer and admin endpoints: policy + one PK lookup per request that
/// re-checks the account (docs/04 §4.8).
/// </summary>
public static class AccessEndpointExtensions
{
    /// <summary>
    /// Customer token required. Blocked → 403 <c>customer.blocked</c>; pending deletion/deleted/missing → 401;
    /// incomplete profile → 403 <c>profile.incomplete</c> when <paramref name="requireCompleteProfile"/>.
    /// </summary>
    public static TBuilder RequireCustomer<TBuilder>(this TBuilder builder, bool requireCompleteProfile = true)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.RequireAuthorization(AuthPolicies.Customer);
        builder.WithMetadata(new BearerSchemeMetadata(AuthSchemes.Customer));
        builder.AddEndpointFilter(new CustomerAccessFilter(requireCompleteProfile));
        return builder;
    }

    /// <summary>
    /// Admin token required, plus <paramref name="permission"/> when given. Inactive → 401; pending password change →
    /// 403 <c>admin.password_change_required</c> unless <paramref name="allowPendingPasswordChange"/>.
    /// </summary>
    public static TBuilder RequireAdmin<TBuilder>(this TBuilder builder, string? permission = null, bool allowPendingPasswordChange = false)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.RequireAuthorization(permission is null ? AuthPolicies.Admin : AuthPolicies.ForPermission(permission));
        builder.WithMetadata(new BearerSchemeMetadata(AuthSchemes.Admin));
        builder.AddEndpointFilter(new AdminAccessFilter(allowPendingPasswordChange));
        return builder;
    }

    /// <summary>Admin token required plus <b>every</b> permission in <paramref name="permissions"/> (e.g. write + pricing).</summary>
    public static TBuilder RequireAdmin<TBuilder>(this TBuilder builder, params string[] permissions)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(permissions);
        if (permissions.Length == 0)
        {
            return builder.RequireAdmin(permission: null);
        }

        builder.RequireAuthorization(permissions.Select(AuthPolicies.ForPermission).ToArray());
        builder.WithMetadata(new BearerSchemeMetadata(AuthSchemes.Admin));
        builder.AddEndpointFilter(new AdminAccessFilter(allowPendingPasswordChange: false));
        return builder;
    }

    /// <summary>The <c>sub</c> claim as a GUID.</summary>
    public static Guid? GetSubjectId(this ClaimsPrincipal user) =>
        Guid.TryParse(user?.FindFirstValue(IdentityClaims.Subject), out var id) ? id : null;

    /// <summary>The <c>sid</c> claim (refresh-token family) as a GUID.</summary>
    public static Guid? GetSessionId(this ClaimsPrincipal user) =>
        Guid.TryParse(user?.FindFirstValue(IdentityClaims.SessionId), out var id) ? id : null;

    /// <summary>
    /// The <c>auth_time</c> of a token returned by OTP verify (some <c>amr</c> claim equals <c>otp</c>), else <c>null</c>
    /// (password sign-in, refreshed tokens, missing or malformed claims; D-055).
    /// </summary>
    public static DateTimeOffset? GetOtpSignInTime(this ClaimsPrincipal user)
    {
        if (user is null || !user.FindAll(IdentityClaims.AuthMethods).Any(c => string.Equals(c.Value, IdentityClaims.OtpMethod, StringComparison.Ordinal)))
        {
            return null;
        }

        if (!long.TryParse(user.FindFirstValue(IdentityClaims.AuthTime), NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
        {
            return null;
        }

        try
        {
            return DateTimeOffset.FromUnixTimeSeconds(seconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    internal static IResult ToProblem(this AccessCheck check) => check switch
    {
        AccessCheck.CustomerBlocked => IdentityErrors.CustomerBlocked.ToProblem(),
        AccessCheck.ProfileIncomplete => IdentityErrors.ProfileIncomplete.ToProblem(),
        AccessCheck.PasswordChangeRequired => IdentityErrors.AdminPasswordChangeRequired.ToProblem(),
        _ => CommonErrors.Unauthorized.ToProblem(),
    };
}

internal sealed class CustomerAccessFilter(bool requireCompleteProfile) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (http.User.GetSubjectId() is not { } customerId || http.User.GetSessionId() is null)
        {
            return CommonErrors.Unauthorized.ToProblem();
        }

        var guard = http.RequestServices.GetRequiredService<IIdentityAccessGuard>();
        var check = await guard.CheckCustomerAsync(customerId, requireCompleteProfile, http.RequestAborted);
        return check == AccessCheck.Allowed ? await next(context) : check.ToProblem();
    }
}

internal sealed class AdminAccessFilter(bool allowPendingPasswordChange) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (http.User.GetSubjectId() is not { } adminUserId || http.User.GetSessionId() is null)
        {
            return CommonErrors.Unauthorized.ToProblem();
        }

        var guard = http.RequestServices.GetRequiredService<IIdentityAccessGuard>();
        var check = await guard.CheckAdminAsync(adminUserId, allowPendingPasswordChange, http.RequestAborted);
        return check == AccessCheck.Allowed ? await next(context) : check.ToProblem();
    }
}
