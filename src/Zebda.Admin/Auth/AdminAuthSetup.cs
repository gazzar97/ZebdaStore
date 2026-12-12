using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Zebda.ApiClient;

namespace Zebda.Admin.Auth;

/// <summary>Admin cookie options (<c>AdminAuth</c> section).</summary>
public sealed class AdminAuthOptions
{
    public const string SectionName = "AdminAuth";

    /// <summary><c>true</c> (default): <c>__Host-</c> cookie, Secure only. <c>false</c> only for plain-HTTP local runs (compose).</summary>
    public bool SecureCookie { get; set; } = true;
}

/// <summary>Cookie authentication, permission policies and the API client with the bearer handler.</summary>
public static class AdminAuthSetup
{
    public const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;
    public const string PermissionPolicyPrefix = "perm:";
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);

    public static IServiceCollection AddAdminAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(AdminAuthOptions.SectionName).Get<AdminAuthOptions>() ?? new AdminAuthOptions();

        services.AddHttpContextAccessor();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IAdminSessionStore, InMemoryAdminSessionStore>();
        services.AddScoped<CircuitServicesAccessor>();
        services.AddScoped<CircuitHandler, ServicesAccessorCircuitHandler>();
        services.AddTransient<ICurrentAdminSession, CurrentAdminSession>();
        services.AddTransient<IAdminTokenRefresher, AdminTokenRefresher>();
        services.AddTransient<AdminAuthHandler>();
        services.AddScoped<Components.Shared.ApiCaller>();
        services.AddSingleton<Components.Shared.ApiImageUrls>();

        services.AddZebdaApiClient(configuration).AddHttpMessageHandler<AdminAuthHandler>();
        services.AddHttpClient(AdminTokenRefresher.HttpClientName, ServiceCollectionExtensions.ConfigureHttpClient);

        services.AddAuthentication(Scheme).AddCookie(Scheme, cookie =>
        {
            cookie.Cookie.Name = options.SecureCookie ? "__Host-zebda-admin" : "zebda-admin";
            cookie.Cookie.HttpOnly = true;
            cookie.Cookie.SameSite = SameSiteMode.Strict;
            cookie.Cookie.Path = "/";
            cookie.Cookie.SecurePolicy = options.SecureCookie ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
            cookie.ExpireTimeSpan = SessionLifetime;
            cookie.SlidingExpiration = false;
            cookie.LoginPath = "/login";
            cookie.AccessDeniedPath = "/access-denied";
            cookie.ReturnUrlParameter = "returnUrl";
            cookie.Events.OnValidatePrincipal = ValidatePrincipalAsync;
        });

        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddCascadingAuthenticationState();
        return services;
    }

    /// <summary>A cookie whose server-side session is gone (logout, refresh refused, Admin restart) is rejected.</summary>
    private static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
    {
        var sessionId = context.Principal?.GetSessionId();
        var store = context.HttpContext.RequestServices.GetRequiredService<IAdminSessionStore>();
        if (sessionId is null || store.Get(sessionId) is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(Scheme);
        }
    }
}

/// <summary>Builds <c>perm:&lt;key&gt;</c> policies on demand (claim <c>perm</c> = key).</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        ArgumentNullException.ThrowIfNull(policyName);

        if (policyName.StartsWith(AdminAuthSetup.PermissionPolicyPrefix, StringComparison.Ordinal))
        {
            return new AuthorizationPolicyBuilder(AdminAuthSetup.Scheme)
                .RequireAuthenticatedUser()
                .RequireClaim(AdminClaims.Permission, policyName[AdminAuthSetup.PermissionPolicyPrefix.Length..])
                .Build();
        }

        return await base.GetPolicyAsync(policyName);
    }
}
