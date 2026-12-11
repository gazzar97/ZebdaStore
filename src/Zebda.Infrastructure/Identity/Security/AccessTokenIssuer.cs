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

    public AccessToken IssueCustomer(Guid customerId, Guid sessionId) =>
        Issue(IdentityClaims.CustomerAudience, IdentityClaims.CustomerActor, customerId, sessionId, permissions: null);

    public AccessToken IssueAdmin(Guid adminUserId, Guid sessionId, IReadOnlyCollection<string> permissions) =>
        Issue(IdentityClaims.AdminAudience, IdentityClaims.AdminActor, adminUserId, sessionId, permissions);

    private AccessToken Issue(string audience, string actorKind, Guid subject, Guid sessionId, IReadOnlyCollection<string>? permissions)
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
