using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Ordering;

/// <summary>P4 AC 16: seeded role × Part A admin endpoint matrix (docs/09 §2); customer/admin token separation.</summary>
[Collection(ApiCollection.Name)]
public class OrderingRbacTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Roles = ["SuperAdmin", "CatalogManager", "OrdersManager", "MarketingManager"];

    /// <summary>(method, url, permission, status when permitted). Unknown ids or empty bodies keep the calls side-effect free.</summary>
    private static readonly (string Method, string Url, string Permission, HttpStatusCode Allowed)[] Endpoints =
    [
        ("GET", "/api/v1/admin/orders", "orders.read", HttpStatusCode.OK),
        ("GET", "/api/v1/admin/orders/{unknown}", "orders.read", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/orders/{unknown}/status", "orders.status", HttpStatusCode.BadRequest),
        ("POST", "/api/v1/admin/orders/{unknown}/cancel", "orders.cancel", HttpStatusCode.BadRequest),
        ("POST", "/api/v1/admin/orders/{unknown}/return", "orders.cancel", HttpStatusCode.BadRequest),
        ("GET", "/api/v1/admin/promo-codes/{unknown}/redemptions", "marketing.read", HttpStatusCode.NotFound),
    ];

    private static readonly Dictionary<string, string[]> Granted = new()
    {
        ["SuperAdmin"] = ["orders.read", "orders.status", "orders.cancel", "marketing.read"],
        ["CatalogManager"] = [],
        ["OrdersManager"] = ["orders.read", "orders.status", "orders.cancel"],
        ["MarketingManager"] = ["orders.read", "marketing.read"],
    };

    private static HttpRequestMessage Build(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url.Replace("{unknown}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal));
        if (method == "POST")
        {
            request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        }

        return request;
    }

    public static TheoryData<string> RoleNames => new(Roles);

    [Theory]
    [MemberData(nameof(RoleNames))]
    public async Task EachSeededRole_GetsExactlyTheOrderEndpointsItsPermissionsAllow(string role)
    {
        var client = await factory.AdminClientAsync(role);
        var failures = new List<string>();

        foreach (var (method, url, permission, allowed) in Endpoints)
        {
            using var request = Build(method, url);
            var response = await client.SendAsync(request, Ct);
            var expected = Granted[role].Contains(permission) ? allowed : HttpStatusCode.Forbidden;
            if (response.StatusCode != expected)
            {
                failures.Add($"{method} {url}: expected {(int)expected}, got {(int)response.StatusCode}");
            }
            else if (expected == HttpStatusCode.Forbidden)
            {
                await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "common.forbidden");
            }
        }

        failures.ShouldBeEmpty();
    }

    [Fact]
    public async Task CustomerTokenOnAdminRoutes_AndAdminTokenOnCustomerRoutes_Are401()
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

        var admin = await factory.SuperAdminClientAsync();
        await (await admin.GetAsync("/api/v1/orders", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        await (await admin.GetAsync($"/api/v1/orders/{Guid.CreateVersion7()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        await (await admin.CustomerCancelAsync(Guid.CreateVersion7())).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
    }
}
