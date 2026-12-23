using System.Net;
using System.Net.Http.Json;
using Zebda.Api.IntegrationTests.Infrastructure;
using static Zebda.Api.IntegrationTests.Gamification.CampaignTestHelpers;

namespace Zebda.Api.IntegrationTests.Gamification;

/// <summary>P5 B1 AC 13: the nine operations for the seeded roles, for each marketing permission alone, and without an admin token.</summary>
[Collection(ApiCollection.Name)]
public class CampaignRbacTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>(method, url, permission, status when permitted): an unknown id, an empty body or a missing If-Match keep the calls free of side effects.</summary>
    private static readonly (string Method, string Url, string Permission, HttpStatusCode Allowed)[] Endpoints =
    [
        ("GET", Url, "marketing.read", HttpStatusCode.OK),
        ("GET", $"{Url}/{{unknown}}", "marketing.read", HttpStatusCode.NotFound),
        ("POST", Url, "marketing.write", HttpStatusCode.BadRequest),
        ("PUT", $"{Url}/{{unknown}}", "marketing.write", HttpStatusCode.PreconditionRequired),
        ("POST", $"{Url}/validate", "marketing.write", HttpStatusCode.OK),
        ("POST", $"{Url}/{{unknown}}/activate", "marketing.publish", HttpStatusCode.NotFound),
        ("POST", $"{Url}/{{unknown}}/pause", "marketing.publish", HttpStatusCode.NotFound),
        ("POST", $"{Url}/{{unknown}}/resume", "marketing.publish", HttpStatusCode.NotFound),
        ("POST", $"{Url}/{{unknown}}/end", "marketing.publish", HttpStatusCode.NotFound),
    ];

    private static HttpRequestMessage Build(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url.Replace("{unknown}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal));
        if (method != "GET")
        {
            request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        }

        return request;
    }

    [Theory]
    [InlineData("SuperAdmin", true)]
    [InlineData("MarketingManager", true)]
    [InlineData("CatalogManager", false)]
    [InlineData("OrdersManager", false)]
    public async Task SeededRole_MayDoEverythingOrNothing(string role, bool isGranted) =>
        await ShouldAllowAsync(await factory.AdminClientAsync(role), isGranted ? ["marketing.read", "marketing.write", "marketing.publish"] : []);

    [Theory]
    [InlineData("marketing.read")]
    [InlineData("marketing.write")]
    [InlineData("marketing.publish")]
    public async Task OnePermission_OpensOnlyItsOperations(string permission)
    {
        var super = await factory.SuperAdminClientAsync();
        var created = await super.PostAsJsonAsync("/api/v1/admin/roles", new { name = "Campaigns-" + Guid.NewGuid().ToString("N")[..8], permissions = new[] { permission } }, Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync(Ct));

        await ShouldAllowAsync(await factory.AdminClientAsync((await created.JsonAsync()).GetProperty("name").GetString()!), [permission]);
    }

    [Fact]
    public async Task CustomerTokenOrNoToken_Gets401()
    {
        var customer = await factory.SignInCompleteCustomerAsync();
        foreach (var client in new[] { factory.Client(customer.AccessToken), factory.Client() })
        {
            foreach (var (method, url, _, _) in Endpoints)
            {
                using var request = Build(method, url);
                await (await client.SendAsync(request, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
            }
        }
    }

    private static async Task ShouldAllowAsync(HttpClient client, string[] permissions)
    {
        var failures = new List<string>();
        foreach (var (method, url, permission, allowed) in Endpoints)
        {
            using var request = Build(method, url);
            var response = await client.SendAsync(request, Ct);
            var expected = permissions.Contains(permission) ? allowed : HttpStatusCode.Forbidden;
            if (response.StatusCode != expected)
            {
                failures.Add($"{method} {url}: expected {(int)expected}, got {(int)response.StatusCode}");
            }
        }

        failures.ShouldBeEmpty();
    }
}
