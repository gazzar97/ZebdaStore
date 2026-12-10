using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 13: <c>PUT /me/devices/current</c> upserts by (customer, SHA-256(deviceId)) and keeps a push token on one row.</summary>
[Collection(ApiCollection.Name)]
public class DeviceTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PutCurrentDevice_UpsertsByDeviceHash()
    {
        var session = await factory.SignInCustomerAsync(platform: "Android");
        var client = factory.Client(session.AccessToken);

        (await client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = session.DeviceId, platform = "Android", fcmToken = "fcm-1" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = session.DeviceId, platform = "Android", fcmToken = "fcm-2" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = "second-device", platform = "Web" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var db = factory.CreateDbContext();
        var devices = await db.CustomerDevices.Where(d => d.CustomerId == session.CustomerId).ToListAsync(Ct);
        devices.Count.ShouldBe(2);
        var first = devices.Single(d => d.DeviceIdHash.SequenceEqual(IdentityTestHelpers.Sha256(session.DeviceId)));
        first.FcmToken.ShouldBe("fcm-2");
        devices.Single(d => d != first).Platform.ShouldBe(DevicePlatform.Web);

        // Null clears the push token.
        await client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = session.DeviceId, platform = "Android", fcmToken = (string?)null }, Ct);
        await using var db2 = factory.CreateDbContext();
        (await db2.CustomerDevices.SingleAsync(d => d.Id == first.Id, Ct)).FcmToken.ShouldBeNull();
    }

    [Fact]
    public async Task SamePushToken_FromAnotherCustomer_IsClearedFromTheFirst()
    {
        var a = await factory.SignInCustomerAsync();
        var b = await factory.SignInCustomerAsync();
        var token = "shared-fcm-" + Guid.NewGuid().ToString("N");

        await factory.Client(a.AccessToken).PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = a.DeviceId, platform = "Android", fcmToken = token }, Ct);
        (await factory.Client(b.AccessToken).PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = b.DeviceId, platform = "iOS", fcmToken = token }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await using var db = factory.CreateDbContext();
        var holders = await db.CustomerDevices.Where(d => d.FcmToken == token).ToListAsync(Ct);
        holders.ShouldHaveSingleItem().CustomerId.ShouldBe(b.CustomerId);
    }

    [Fact]
    public async Task InvalidPlatformOrMissingDevice_Returns400()
    {
        var session = await factory.SignInCustomerAsync();
        var client = factory.Client(session.AccessToken);

        (await client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = "x", platform = "Symbian" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await (await client.PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId = "", platform = "Android" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
    }
}
