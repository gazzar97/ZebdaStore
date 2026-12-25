using System.Net;
using System.Net.Http.Json;
using Zebda.Api.Http.RateLimiting;
using Zebda.Api.IntegrationTests.Gamification;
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

    /// <summary>P5 B3d AC 6. Codes that cannot exist, so refused attempts count, and nobody can try codes until one works.</summary>
    [Fact]
    public async Task InvitesAreLimitedPerAddress_AndJoiningPerCustomer()
    {
        RateLimitPolicies.PerIpDefaults[RateLimitPolicies.GroupInviteLookup].ShouldBe((60, 60));
        RateLimitPolicies.PerUserDefaults[RateLimitPolicies.GroupJoin].ShouldBe((10, 3600));
        await using var host = factory.WithWebHostBuilder(builder => builder
            .UseSetting("RateLimiting:Policies:group-invite-lookup:PermitLimit", "60").UseSetting("RateLimiting:Policies:group-join:PermitLimit", "10"));
        var people = await factory.PeopleAsync(2);
        var ct = TestContext.Current.CancellationToken;
        HttpClient From(string ip, GroupPerson? person = null)
        {
            var client = person is null ? host.CreateClient() : host.SameUser(factory.ClientOf(person));
            client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, ip);
            return client;
        }

        async Task TooManyAsync(HttpResponseMessage response, int window)
        {
            await response.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");
            response.Headers.RetryAfter!.Delta!.Value.ShouldBeInRange(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(window));
        }

        const string Preview = GroupTestHelpers.Url + "/invite/nope";
        var (guest, first, second) = (From("198.51.100.61"), From("198.51.100.61", people[0]), From("198.51.100.61", people[1]));
        for (var i = 0; i < 60; i++)
        {
            (await (i % 2 == 0 ? guest : first).GetAsync(Preview, ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        await TooManyAsync(await guest.GetAsync(Preview, ct), 60);
        await TooManyAsync(await second.GetAsync(Preview, ct), 60);
        (await From("198.51.100.62").GetAsync(Preview, ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        for (var i = 0; i < 10; i++)
        {
            (await first.JoinAsync("nope")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        await TooManyAsync(await first.JoinAsync("nope"), 3600);
        await TooManyAsync(await From("198.51.100.63", people[0]).JoinAsync("nope"), 3600);
        (await second.JoinAsync("nope")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    /// <summary>
    /// P5 B3c AC 11: one limit for the cart and the own items of a group together. It is lowered here, because 120 requests can take more
    /// than the minute on a busy machine.
    /// </summary>
    [Fact]
    public async Task CartAndGroupItems_ShareOneLimit_PerCustomer()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var host = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:Policies:cart-quote:PermitLimit", "6"));
        var admin = await factory.SuperAdminClientAsync();
        var people = await factory.PeopleAsync(2);
        var product = await admin.NewVariantAsync();
        var group = await factory.FilledGroupAsync(await admin.CampaignInAsync("Active"), (people[0], [(product, 1)]), (people[1], []));
        var (organiser, friend) = (host.SameUser(factory.ClientOf(people[0])), host.SameUser(factory.ClientOf(people[1])));
        var item = $"{GroupTestHelpers.Url}/{group.Id}/items/{product}";
        var member = (await factory.LoadGroupAsync(group.Id)).Members.Single(m => m.CustomerId == people[1].Id).Id;
        RateLimitPolicies.PerUserDefaults[RateLimitPolicies.CartAndQuote].ShouldBe((120, 60));
        for (var i = 0; i < 2; i++)
        {
            (await organiser.GetAsync("/api/v1/cart", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await organiser.PutAsJsonAsync(item, new { quantity = 2 + i }, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
            (await organiser.DeleteAsync($"{GroupTestHelpers.Url}/{group.Id}/items/{Guid.CreateVersion7()}", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        foreach (var refused in new[] { await organiser.PutAsJsonAsync(item, new { quantity = 3 }, ct), await organiser.DeleteAsync(item, ct), await organiser.GetAsync("/api/v1/cart", ct) })
        {
            await refused.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");
            refused.Headers.RetryAfter!.Delta!.Value.ShouldBeInRange(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
        }

        (await friend.PutAsJsonAsync(item, new { quantity = 3 }, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // A blocked line of a friend can still be cleared: this endpoint has the default limit.
        (await organiser.DeleteAsync($"{GroupTestHelpers.Url}/{group.Id}/members/{member}/items/{product}", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await organiser.GetAsync($"{GroupTestHelpers.Url}/{group.Id}", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
