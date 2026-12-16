using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Zebda.Application.Identity;
using Zebda.Application.Identity.Abstractions;

namespace Zebda.Infrastructure.Identity.Security;

/// <summary>ES256 access tokens with the claims of docs/04 §4.8 (no phone number or other PII).</summary>
internal sealed class AccessTokenIssuer(JwtSigningKeyProvider keys, IOptions<JwtOptions> options, TimeProvider timeProvider) : IAccessTokenIssuer
{
    private static readonly JsonWebTokenHandler Handler = new() { SetDefaultTimesOnTokenCreation = false };

    public AccessToken IssueCustomer(Guid customerId, Guid sessionId, CustomerSignInMethod? signIn = null) =>
        Issue(IdentityClaims.CustomerAudience, IdentityClaims.CustomerActor, customerId, sessionId, permissions: null, signIn);

    public AccessToken IssueAdmin(Guid adminUserId, Guid sessionId, IReadOnlyCollection<string> permissions) =>
        Issue(IdentityClaims.AdminAudience, IdentityClaims.AdminActor, adminUserId, sessionId, permissions, signIn: null);

    private AccessToken Issue(
        string audience, string actorKind, Guid subject, Guid sessionId, IReadOnlyCollection<string>? permissions, CustomerSignInMethod? signIn)
    {
        var settings = options.Value;
        var now = timeProvider.GetUtcNow();
        var expires = now.AddMinutes(settings.AccessTokenMinutes);

        var claims = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [IdentityClaims.Subject] = subject.ToString(),
            [IdentityClaims.ActorKind] = actorKind,
            [IdentityClaims.SessionId] = sessionId.ToString(),
            [JwtRegisteredClaimNames.Jti] = Guid.CreateVersion7().ToString(),
        };
        if (permissions is { Count: > 0 })
        {
            claims[IdentityClaims.Permission] = permissions.ToArray();
        }

        if (signIn is { } method)
        {
            // RFC 8176 "amr" is always an array; "auth_time" is a NumericDate (D-055).
            claims[IdentityClaims.AuthMethods] = new[] { method == CustomerSignInMethod.Otp ? IdentityClaims.OtpMethod : IdentityClaims.PasswordMethod };
            claims[IdentityClaims.AuthTime] = now.ToUnixTimeSeconds();
        }

        var token = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Claims = claims,
            SigningCredentials = keys.SigningCredentials,
        });

        return new AccessToken(token, expires);
    }
}
