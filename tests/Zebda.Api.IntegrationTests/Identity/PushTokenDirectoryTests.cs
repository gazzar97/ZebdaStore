using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>P4 Part B (B3): <see cref="IPushTokenDirectory"/> reads and prunes <c>identity.customer_devices.fcm_token</c>.</summary>
[Collection(ApiCollection.Name)]
public class PushTokenDirectoryTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task RegisterAsync(CustomerSession session, string deviceId, string platform, string? token)
    {
        var response = await factory.Client(session.AccessToken)
            .PutAsJsonAsync("/api/v1/me/devices/current", new { deviceId, platform, fcmToken = token }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private async Task<T> WithDirectoryAsync<T>(Func<IPushTokenDirectory, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<IPushTokenDirectory>());
    }

    [Fact]
    public async Task GetTokens_ReturnsOnlyTheCustomersDevicesWithAToken()
    {
        var customer = await factory.SignInCustomerAsync();
        var other = await factory.SignInCustomerAsync();
        var phone = "dir-phone-" + Guid.NewGuid().ToString("N");
        var iphone = "dir-ios-" + Guid.NewGuid().ToString("N");
        await RegisterAsync(customer, customer.DeviceId, "Android", phone);
        await RegisterAsync(customer, "ios-" + Guid.NewGuid().ToString("N"), "iOS", iphone);
        await RegisterAsync(customer, "no-token-" + Guid.NewGuid().ToString("N"), "Web", null);
        await RegisterAsync(other, other.DeviceId, "Android", "dir-other-" + Guid.NewGuid().ToString("N"));

        var targets = await WithDirectoryAsync(d => d.GetTokensAsync(customer.CustomerId, Ct));

        await using var db = factory.CreateDbContext();
        var devices = await db.CustomerDevices.AsNoTracking().Where(d => d.CustomerId == customer.CustomerId && d.FcmToken != null).ToListAsync(Ct);
        targets.Select(t => (t.Token, t.Platform)).ShouldBe([(phone, DevicePlatformKind.Android), (iphone, DevicePlatformKind.Ios)], ignoreOrder: true);
        targets.Select(t => t.DeviceId).ShouldBe(devices.Select(d => d.Id), ignoreOrder: true);
        (await WithDirectoryAsync(d => d.GetTokensAsync(Guid.CreateVersion7(), Ct))).ShouldBeEmpty();
    }

    [Fact]
    public async Task RemoveToken_ClearsOnlyThatToken()
    {
        var customer = await factory.SignInCustomerAsync();
        var invalid = "dir-invalid-" + Guid.NewGuid().ToString("N");
        var valid = "dir-valid-" + Guid.NewGuid().ToString("N");
        await RegisterAsync(customer, customer.DeviceId, "Android", invalid);
        await RegisterAsync(customer, "second-" + Guid.NewGuid().ToString("N"), "Android", valid);

        await WithDirectoryAsync(async d =>
        {
            await d.RemoveTokenAsync(invalid, Ct);
            await d.RemoveTokenAsync(invalid, Ct); // a token no longer stored is a no-op
            return 0;
        });

        await using var db = factory.CreateDbContext();
        var tokens = await db.CustomerDevices.AsNoTracking().Where(d => d.CustomerId == customer.CustomerId).Select(d => d.FcmToken).ToListAsync(Ct);
        tokens.ShouldBe([null, valid], ignoreOrder: true);
        (await WithDirectoryAsync(d => d.GetTokensAsync(customer.CustomerId, Ct))).Select(t => t.Token).ShouldBe([valid]);
    }

    /// <summary>B2 review condition 1: the platform is mapped by name for every Identity value.</summary>
    [Fact]
    public void Platform_IsMappedByName()
    {
        Enum.GetNames<DevicePlatformKind>().ShouldBe(Enum.GetNames<DevicePlatform>());
        foreach (var platform in Enum.GetValues<DevicePlatform>())
        {
            PushTokenDirectory.ToKind(platform).ToString().ShouldBe(platform.ToString());
        }
    }
}
