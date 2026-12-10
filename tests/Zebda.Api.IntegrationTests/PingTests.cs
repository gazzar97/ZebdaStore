using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class PingTests(ZebdaApiFactory factory)
{
    [Fact]
    public async Task Ping_ReturnsOk_WithUtcServerTimeFromTimeProvider()
    {
        var now = new DateTimeOffset(2026, 12, 10, 14, 3, 0, TimeSpan.Zero);
        await using var app = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new FakeTimeProvider(now))));

        var response = await app.CreateClient().GetAsync("/api/v1/ping", TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/json");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        body.GetProperty("status").GetString().ShouldBe("ok");
        body.GetProperty("serverTime").GetString().ShouldBe("2026-12-10T14:03:00Z");
    }

    [Fact]
    public async Task Ping_WithSystemClock_ReturnsCurrentUtcTime()
    {
        var response = await factory.CreateClient().GetAsync("/api/v1/ping", TestContext.Current.CancellationToken);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var serverTime = body.GetProperty("serverTime").GetString()!;
        serverTime.ShouldEndWith("Z");
        (DateTimeOffset.UtcNow - DateTimeOffset.Parse(serverTime, System.Globalization.CultureInfo.InvariantCulture)).Duration()
            .ShouldBeLessThan(TimeSpan.FromMinutes(1));
    }
}
