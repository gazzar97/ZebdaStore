using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Zebda.Application.Identity;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Infrastructure.Identity.Security;

namespace Zebda.Api.Http.Auth;

/// <summary>Authentication scheme and policy names (docs/04 §4.8).</summary>
public static class AuthSchemes
{
    /// <summary>JWT bearer scheme for customer tokens (audience <c>zebda-customer</c>).</summary>
    public const string Customer = "Customer";

    /// <summary>JWT bearer scheme for admin tokens (audience <c>zebda-admin</c>).</summary>
    public const string Admin = "Admin";
}

public static class AuthPolicies
{
    public const string Customer = "Customer";

    public const string Admin = "Admin";

    public const string PermissionPrefix = "perm:";

    public static string ForPermission(string permission) => PermissionPrefix + permission;
}

/// <summary>Two JWT bearer schemes (ES256, issuer, audience, 30 s skew) and the customer/admin/permission policies.</summary>
public static class AuthSetup
{
    public static readonly TimeSpan ClockSkew = TimeSpan.FromSeconds(30);

    public static IServiceCollection AddZebdaAuth(this IServiceCollection services)
    {
        services.AddAuthentication()
            .AddJwtBearer(AuthSchemes.Customer)
            .AddJwtBearer(AuthSchemes.Admin);

        services.AddOptions<JwtBearerOptions>(AuthSchemes.Customer)
            .Configure<JwtSigningKeyProvider, IOptions<JwtOptions>, TimeProvider>((options, keys, jwt, time) =>
                Configure(options, IdentityClaims.CustomerAudience, keys, jwt.Value, time));
        services.AddOptions<JwtBearerOptions>(AuthSchemes.Admin)
            .Configure<JwtSigningKeyProvider, IOptions<JwtOptions>, TimeProvider>((options, keys, jwt, time) =>
                Configure(options, IdentityClaims.AdminAudience, keys, jwt.Value, time));

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.Customer, policy => policy
                .AddAuthenticationSchemes(AuthSchemes.Customer)
                .RequireAuthenticatedUser()
                .RequireClaim(IdentityClaims.ActorKind, IdentityClaims.CustomerActor))
            .AddPolicy(AuthPolicies.Admin, policy => policy
                .AddAuthenticationSchemes(AuthSchemes.Admin)
                .RequireAuthenticatedUser()
                .RequireClaim(IdentityClaims.ActorKind, IdentityClaims.AdminActor));

        services.AddAuthorization(options =>
        {
            foreach (var permission in Permissions.AllKeys)
            {
                options.AddPolicy(AuthPolicies.ForPermission(permission), policy => policy
                    .AddAuthenticationSchemes(AuthSchemes.Admin)
                    .RequireAuthenticatedUser()
                    .RequireClaim(IdentityClaims.ActorKind, IdentityClaims.AdminActor)
                    .RequireClaim(IdentityClaims.Permission, permission));
            }
        });

        return services;
    }

    private static void Configure(JwtBearerOptions options, string audience, JwtSigningKeyProvider keys, JwtOptions jwt, TimeProvider time)
    {
        options.MapInboundClaims = false;
        options.RequireHttpsMetadata = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = keys.Key,
            ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256],
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = ClockSkew,
            NameClaimType = IdentityClaims.Subject,
            RoleClaimType = IdentityClaims.Permission,
            LifetimeValidator = (notBefore, expires, _, _) =>
            {
                var now = time.GetUtcNow().UtcDateTime;
                return expires is { } exp && now < exp.ToUniversalTime() + ClockSkew
                    && (notBefore is not { } nbf || now + ClockSkew >= nbf.ToUniversalTime());
            },
        };
        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                context.Response.Headers.WWWAuthenticate = "Bearer";
                await CommonErrors.Unauthorized.ToProblem().ExecuteAsync(context.HttpContext);
            },
            OnForbidden = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return CommonErrors.Forbidden.ToProblem().ExecuteAsync(context.HttpContext);
            },
        };
    }
}
