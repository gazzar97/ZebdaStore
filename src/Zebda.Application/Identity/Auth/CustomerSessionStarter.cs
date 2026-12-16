using Microsoft.Extensions.Options;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Identity;

namespace Zebda.Application.Identity.Auth;

/// <summary>A refresh-token family started inside the caller's transaction, not yet committed.</summary>
internal sealed record StartedCustomerSession(Guid FamilyId, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

/// <summary>
/// Sign-in steps shared by OTP verify and password login (docs/06 §2.1): register the device, start a refresh-token
/// family, and — after the caller saved and committed — issue the access token and build the response.
/// </summary>
internal sealed class CustomerSessionStarter(
    IRefreshTokenRepository refreshTokens,
    ITokenHasher tokenHasher,
    IRefreshTokenGenerator refreshTokenGenerator,
    IAccessTokenIssuer accessTokenIssuer,
    IOptions<JwtOptions> jwtOptions)
{
    /// <summary>Touches the device and adds a new refresh token (saved by the caller's unit of work).</summary>
    public StartedCustomerSession Start(Customer customer, string deviceId, DevicePlatform platform, DateTimeOffset now)
    {
        customer.TouchDevice(tokenHasher.Hash(deviceId), platform.ToDomain(), now);

        var familyId = Guid.CreateVersion7();
        var refreshToken = refreshTokenGenerator.Generate();
        var stored = RefreshToken.Issue(
            customer.Id, familyId, tokenHasher.Hash(refreshToken), deviceId, now, TimeSpan.FromDays(jwtOptions.Value.CustomerRefreshTokenDays));
        refreshTokens.Add(stored);
        return new StartedCustomerSession(familyId, refreshToken, stored.ExpiresAt);
    }

    /// <summary>Issues the sign-in access token (with <c>amr</c>/<c>auth_time</c>) for a committed session.</summary>
    public CustomerAuthResponse Complete(Customer customer, StartedCustomerSession session, bool isNew, CustomerSignInMethod signIn)
    {
        var access = accessTokenIssuer.IssueCustomer(customer.Id, session.FamilyId, signIn);
        return new CustomerAuthResponse(
            access.Token,
            access.ExpiresAt.UtcDateTime,
            session.RefreshToken,
            session.RefreshTokenExpiresAt.UtcDateTime,
            new AuthCustomer(customer.Id, customer.FullName, customer.ProfileComplete, isNew, customer.PasswordSet));
    }
}
