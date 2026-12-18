using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Identity.Contracts;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>
/// P4 Part B (B5), AC 8: <c>POST /auth/logout</c> clears <c>fcm_token</c> on the device row of the calling session
/// (<c>device_id_hash</c> = SHA-256 of the family's <c>device_id</c>, 06 §2.1, D-053); other devices keep theirs.
/// </summary>
[Collection(ApiCollection.Name)]
public class LogoutClearsPushTokenTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewToken(string prefix) => prefix + "-" + Guid.NewGuid().ToString("N");

    private async Task RegisterAsync(CustomerSession session, string deviceId, string? token)
    {
        var response = await factory.Client(session.AccessToken)
            .PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId, platform = "Android", fcmToken = token }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task LogoutAsync(CustomerSession session) =>
        (await factory.Client(session.AccessToken).PostAsync("/api/v1/auth/logout", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

    private async Task<string?> TokenOfAsync(Guid customerId, string deviceId)
    {
        await using var db = factory.CreateDbContext();
        var hash = IdentityTestHelpers.Sha256(deviceId);
        var device = await db.CustomerDevices.AsNoTracking().SingleAsync(d => d.CustomerId == customerId && d.DeviceIdHash == hash, Ct);
        return device.FcmToken;
    }

    [Fact]
    public async Task Logout_ClearsTheSessionDevicesToken_OtherDevicesAndCustomersKeepTheirs()
    {
        var phone = IdentityTestHelpers.RandomLocalPhone();
        var deviceA = "logout-a-" + Guid.NewGuid().ToString("N");
        var deviceB = "logout-b-" + Guid.NewGuid().ToString("N");
        var first = await factory.SignInCustomerAsync(phone, deviceA);
        var other = await factory.SignInCustomerAsync();
        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61));
        var second = await factory.SignInCustomerAsync(phone, deviceB);
        second.CustomerId.ShouldBe(first.CustomerId);

        var tokenA = NewToken("logout-fcm-a");
        var tokenB = NewToken("logout-fcm-b");
        var otherToken = NewToken("logout-fcm-other");
        await RegisterAsync(first, deviceA, tokenA);
        await RegisterAsync(second, deviceB, tokenB);
        await RegisterAsync(other, other.DeviceId, otherToken);

        await LogoutAsync(first);

        (await TokenOfAsync(first.CustomerId, deviceA)).ShouldBeNull();
        (await TokenOfAsync(first.CustomerId, deviceB)).ShouldBe(tokenB);
        (await TokenOfAsync(other.CustomerId, other.DeviceId)).ShouldBe(otherToken);

        // The push path (B3 directory) no longer targets the signed-out device.
        await using var scope = factory.Services.CreateAsyncScope();
        var targets = await scope.ServiceProvider.GetRequiredService<IPushTokenDirectory>().GetTokensAsync(first.CustomerId, Ct);
        targets.Select(t => t.Token).ShouldBe([tokenB]);
    }

    [Fact]
    public async Task Logout_IsIdempotent_AndALaterDeviceRegistrationSetsTheTokenAgain()
    {
        var phone = IdentityTestHelpers.RandomLocalPhone();
        var device = "logout-again-" + Guid.NewGuid().ToString("N");
        var session = await factory.SignInCustomerAsync(phone, device);
        await RegisterAsync(session, device, NewToken("logout-fcm"));

        await LogoutAsync(session);
        await LogoutAsync(session);
        (await TokenOfAsync(session.CustomerId, device)).ShouldBeNull();

        // Signing in again on the same phone and registering the device restores pushes (AC 8).
        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61));
        var again = await factory.SignInCustomerAsync(phone, device);
        again.CustomerId.ShouldBe(session.CustomerId);
        var fresh = NewToken("logout-fcm-fresh");
        await RegisterAsync(again, device, fresh);

        (await TokenOfAsync(session.CustomerId, device)).ShouldBe(fresh);
    }

    [Fact]
    public async Task Logout_OfADeviceWithoutToken_Succeeds_AndLeavesOtherDevicesUntouched()
    {
        var phone = IdentityTestHelpers.RandomLocalPhone();
        var deviceA = "logout-none-a-" + Guid.NewGuid().ToString("N");
        var deviceB = "logout-none-b-" + Guid.NewGuid().ToString("N");
        var first = await factory.SignInCustomerAsync(phone, deviceA);
        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61));
        var second = await factory.SignInCustomerAsync(phone, deviceB);
        var tokenB = NewToken("logout-none-fcm-b");
        await RegisterAsync(second, deviceB, tokenB);

        await LogoutAsync(first);

        (await TokenOfAsync(first.CustomerId, deviceA)).ShouldBeNull();
        (await TokenOfAsync(first.CustomerId, deviceB)).ShouldBe(tokenB);
        await (await factory.RefreshCustomerAsync(first.RefreshToken, deviceA)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
    }

    [Fact]
    public async Task OneAccountPerToken_StillHolds_AfterLogout()
    {
        var a = await factory.SignInCustomerAsync();
        var b = await factory.SignInCustomerAsync();
        var shared = NewToken("logout-shared");
        await RegisterAsync(a, a.DeviceId, shared);

        await LogoutAsync(a);
        await RegisterAsync(b, b.DeviceId, shared);
        await RegisterAsync(a, a.DeviceId, shared);

        await using var db = factory.CreateDbContext();
        (await db.CustomerDevices.AsNoTracking().Where(d => d.FcmToken == shared).ToListAsync(Ct))
            .ShouldHaveSingleItem().CustomerId.ShouldBe(a.CustomerId);
    }
}
