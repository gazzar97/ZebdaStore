using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 13: <c>GET /images/{id}/{size}</c> headers, conditional requests, 404 and its own rate limit.</summary>
[Collection(ApiCollection.Name)]
public class ImageEndpointTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rendition_IsServedWithImmutableCacheHeaders()
    {
        var id = await (await factory.SuperAdminClientAsync()).UploadImageIdAsync();

        var response = await factory.Client().GetAsync($"/api/v1/images/{id}/medium", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/webp");
        response.Headers.CacheControl!.ToString().ShouldBe("public, max-age=31536000, immutable");
        response.Headers.ETag!.Tag.ShouldBe($"\"{id:N}-medium\"");
        response.Headers.GetValues("X-Content-Type-Options").ShouldBe(["nosniff"]);
        (await response.Content.ReadAsByteArrayAsync(Ct)).Length.ShouldBeGreaterThan(0);

        var conditional = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/images/{id}/medium");
        conditional.Headers.IfNoneMatch.Add(new EntityTagHeaderValue($"\"{id:N}-medium\""));
        var notModified = await factory.Client().SendAsync(conditional, Ct);
        notModified.StatusCode.ShouldBe(HttpStatusCode.NotModified);
        (await notModified.Content.ReadAsByteArrayAsync(Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task UnknownImageOrSize_IsNotFound()
    {
        var id = await (await factory.SuperAdminClientAsync()).UploadImageIdAsync();

        await (await factory.Client().GetAsync($"/api/v1/images/{id}/huge", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await factory.Client().GetAsync($"/api/v1/images/{Guid.NewGuid()}/thumb", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task ImagesPolicy_LimitsPerIp_WithoutConsumingTheGlobalLimiter()
    {
        var id = await (await factory.SuperAdminClientAsync()).UploadImageIdAsync();
        await using var limited = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("RateLimiting:Policies:images:PermitLimit", "12");
            b.UseSetting("RateLimiting:Default:PermitLimit", "5");
        });
        var client = limited.CreateClient();
        client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, "10.77.0.1");

        for (var i = 0; i < 12; i++)
        {
            (await client.GetAsync($"/api/v1/images/{id}/thumb", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await client.GetAsync("/api/v1/home", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await client.GetAsync($"/api/v1/images/{id}/thumb", Ct)).ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");

        var other = limited.CreateClient();
        other.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, "10.77.0.2");
        (await other.GetAsync($"/api/v1/images/{id}/thumb", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UnmatchedPathsUnderTheImagePrefix_StayUnderTheGlobalLimiter()
    {
        await using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:Default:PermitLimit", "3"));
        var client = limited.CreateClient();
        client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, "10.77.0.3");

        for (var i = 0; i < 3; i++)
        {
            (await client.GetAsync("/api/v1/images/not-an-id/thumb", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        await (await client.GetAsync("/api/v1/images/not-an-id/thumb", Ct)).ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");
    }
}
