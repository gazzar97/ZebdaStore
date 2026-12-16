using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 7–9: customer access token, refresh rotation with reuse detection, logout.</summary>
[Collection(ApiCollection.Name)]
public class CustomerTokenTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<HttpResponseMessage> RefreshAsync(string refreshToken, string deviceId) =>
        factory.Client().PostAsJsonAsync("/api/v1/auth/token/refresh", new { refreshToken, deviceId }, Ct);

    [Fact]
    public async Task AccessToken_IsEs256_WithDocumentedClaims_AndNoPii()
    {
        var session = await factory.SignInCustomerAsync();

        IdentityTestHelpers.JwtHeader(session.AccessToken).GetProperty("alg").GetString().ShouldBe("ES256");
        var payload = IdentityTestHelpers.JwtPayload(session.AccessToken);
        payload.GetProperty("iss").GetString().ShouldBe("zebda-api");
        payload.GetProperty("aud").GetString().ShouldBe("zebda-customer");
        payload.GetProperty("sub").GetString().ShouldBe(session.CustomerId.ToString());
        payload.GetProperty("actor_kind").GetString().ShouldBe("customer");
        Guid.TryParse(payload.GetProperty("sid").GetString(), out _).ShouldBeTrue();
        payload.GetProperty("jti").GetString().ShouldNotBeNullOrWhiteSpace();
        (payload.GetProperty("exp").GetInt64() - payload.GetProperty("iat").GetInt64()).ShouldBe(15 * 60);

        var raw = payload.GetRawText();
        raw.ShouldNotContain(session.Phone[1..]);
        raw.ShouldNotContain("phone", Case.Insensitive);

        await using var db = factory.CreateDbContext();
        var familyId = (await db.RefreshTokens.SingleAsync(t => t.CustomerId == session.CustomerId, Ct)).FamilyId;
        payload.GetProperty("sid").GetString().ShouldBe(familyId.ToString());
    }

    [Fact]
    public async Task CustomerToken_IsRejectedOnAdminRoutes_AndAdminTokenOnCustomerRoutes()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        var admin = await factory.SignInSuperAdminAsync();

        var adminRoute = await factory.Client(customer.AccessToken).GetAsync("/api/v1/admin/me", Ct);
        await adminRoute.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");

        var customerRoute = await factory.Client(admin.AccessToken).GetAsync("/api/v1/me", Ct);
        await customerRoute.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");

        (await factory.Client(customer.AccessToken).GetAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ExpiredAccessToken_Returns401()
    {
        var session = await factory.SignInCustomerAsync();
        using var travel = factory.Clock.Travel(TimeSpan.FromMinutes(16));

        var response = await factory.Client(session.AccessToken).GetAsync("/api/v1/me", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        response.Headers.WwwAuthenticate.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task TamperedAccessToken_Returns401()
    {
        var session = await factory.SignInCustomerAsync();
        var parts = session.AccessToken.Split('.');
        var payload = IdentityTestHelpers.JwtPayload(session.AccessToken).GetRawText()
            .Replace(session.CustomerId.ToString(), Guid.CreateVersion7().ToString(), StringComparison.Ordinal);
        var forged = parts[0] + "." + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(payload)).TrimEnd('=').Replace('+', '-').Replace('/', '_') + "." + parts[2];

        await (await factory.Client(forged).GetAsync("/api/v1/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        await (await factory.Client("not-a-jwt").GetAsync("/api/v1/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        await (await factory.Client().GetAsync("/api/v1/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
    }

    [Fact]
    public async Task Refresh_RotatesTheToken()
    {
        var session = await factory.SignInCustomerAsync();

        var response = await RefreshAsync(session.RefreshToken, session.DeviceId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.JsonAsync();
        var newRefresh = body.GetProperty("refreshToken").GetString()!;
        newRefresh.ShouldNotBe(session.RefreshToken);
        body.GetProperty("accessToken").GetString().ShouldNotBe(session.AccessToken);
        body.GetProperty("customer").GetProperty("isNew").GetBoolean().ShouldBeFalse();

        await using var db = factory.CreateDbContext();
        var oldHash = IdentityTestHelpers.Sha256(session.RefreshToken);
        var newHash = IdentityTestHelpers.Sha256(newRefresh);
        var old = await db.RefreshTokens.SingleAsync(t => t.TokenHash == oldHash, Ct);
        var current = await db.RefreshTokens.SingleAsync(t => t.TokenHash == newHash, Ct);
        old.RevokedAt.ShouldNotBeNull();
        old.ReplacedById.ShouldBe(current.Id);
        current.FamilyId.ShouldBe(old.FamilyId);
        (current.ExpiresAt - current.CreatedAt).ShouldBe(TimeSpan.FromDays(30));
        (await RefreshAsync(newRefresh, session.DeviceId)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ReusingARotatedToken_RevokesTheWholeFamily()
    {
        var session = await factory.SignInCustomerAsync();
        var newest = (await (await RefreshAsync(session.RefreshToken, session.DeviceId)).JsonAsync()).GetProperty("refreshToken").GetString()!;

        var reuse = await RefreshAsync(session.RefreshToken, session.DeviceId);

        await reuse.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        await (await RefreshAsync(newest, session.DeviceId)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        await using var db = factory.CreateDbContext();
        (await db.RefreshTokens.Where(t => t.CustomerId == session.CustomerId).ToListAsync(Ct)).ShouldAllBe(t => t.RevokedAt != null);
    }

    [Fact]
    public async Task WrongDevice_Unknown_Expired_Tokens_Return401()
    {
        var session = await factory.SignInCustomerAsync();

        await (await RefreshAsync(session.RefreshToken, "other-device")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        await (await RefreshAsync("unknown-token", session.DeviceId)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");

        using (factory.Clock.Travel(TimeSpan.FromDays(31)))
        {
            await (await RefreshAsync(session.RefreshToken, session.DeviceId)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        }
    }

    [Fact]
    public async Task Refresh_WithEmptyBody_Returns400()
    {
        var response = await RefreshAsync(string.Empty, string.Empty);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
    }

    [Fact]
    public async Task Refresh_ForBlockedCustomer_Returns403()
    {
        var session = await factory.SignInCustomerAsync();
        await factory.SetCustomerStatusAsync(session.CustomerId, CustomerStatus.Blocked);

        await (await RefreshAsync(session.RefreshToken, session.DeviceId)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
    }

    [Fact]
    public async Task Logout_RevokesOnlyTheCallingSession_AndIsIdempotent()
    {
        var phone = IdentityTestHelpers.RandomLocalPhone();
        var first = await factory.SignInCustomerAsync(phone, "device-a");
        using (factory.Clock.Travel(TimeSpan.FromSeconds(61)))
        {
            var second = await factory.SignInCustomerAsync(phone, "device-b");
            second.CustomerId.ShouldBe(first.CustomerId);

            var logout = await factory.Client(first.AccessToken).PostAsync("/api/v1/auth/logout", null, Ct);
            logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            (await factory.Client(first.AccessToken).PostAsync("/api/v1/auth/logout", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

            await (await RefreshAsync(first.RefreshToken, "device-a")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
            (await RefreshAsync(second.RefreshToken, "device-b")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Logout_WithoutToken_Returns401()
    {
        await (await factory.Client().PostAsync("/api/v1/auth/logout", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
    }

    [Fact]
    public async Task RefreshedToken_HasNoAmrOrAuthTime_AndReportsPasswordSet()
    {
        // AUTH (D-055) AC 3, 16.
        var session = await factory.SignInCustomerAsync();

        var response = await RefreshAsync(session.RefreshToken, session.DeviceId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.JsonAsync();
        body.GetProperty("customer").GetProperty("passwordSet").GetBoolean().ShouldBeFalse();
        var payload = IdentityTestHelpers.JwtPayload(body.GetProperty("accessToken").GetString()!);
        payload.TryGetProperty("amr", out _).ShouldBeFalse();
        payload.TryGetProperty("auth_time", out _).ShouldBeFalse();
        payload.GetProperty("sub").GetString().ShouldBe(session.CustomerId.ToString());
        payload.GetProperty("sid").GetString().ShouldBe(IdentityTestHelpers.JwtPayload(session.AccessToken).GetProperty("sid").GetString());
        payload.GetProperty("aud").GetString().ShouldBe("zebda-customer");
        payload.GetProperty("actor_kind").GetString().ShouldBe("customer");
    }
}
