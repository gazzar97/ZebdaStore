using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class RateLimitingTests(ZebdaApiFactory factory)
{
    [Fact]
    public async Task ThirdRequestInWindow_Returns429_WithRetryAfter()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:Default:PermitLimit", "2"));
        var client = limited.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        (await client.GetAsync("/api/v1/ping", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/api/v1/ping", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var third = await client.GetAsync("/api/v1/ping", ct);

        await third.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");
        third.Headers.RetryAfter.ShouldNotBeNull();
        third.Headers.RetryAfter!.Delta!.Value.ShouldBeGreaterThan(TimeSpan.Zero);
    }

    [Fact]
    public async Task HealthEndpoints_AreNeverRateLimited()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:Default:PermitLimit", "1"));
        var client = limited.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            (await client.GetAsync("/health/live", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await client.GetAsync("/health/ready", TestContext.Current.CancellationToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }
}
