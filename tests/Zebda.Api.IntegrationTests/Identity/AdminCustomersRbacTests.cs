using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>
/// P4 Part B (B6) AC 11: seeded role × customers admin endpoint matrix (docs/09 §2): Orders Manager and Super Admin
/// manage, Marketing Manager reads only, Catalog Manager gets 403; customer tokens and anonymous callers get 401.
/// P5 A4a AC 6: adjusting credit is for Super Admin and Marketing Manager, reading it for everyone with <c>customers.read</c>.
/// </summary>
[Collection(ApiCollection.Name)]
public class AdminCustomersRbacTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Roles = ["SuperAdmin", "CatalogManager", "OrdersManager", "MarketingManager"];

    /// <summary>(method, url, permission, status when permitted). Unknown ids or empty bodies keep the calls side-effect free.</summary>
    private static readonly (string Method, string Url, string Permission, HttpStatusCode Allowed)[] Endpoints =
    [
        ("GET", "/api/v1/admin/customers", "customers.read", HttpStatusCode.OK),
        ("GET", "/api/v1/admin/customers/{unknown}", "customers.read", HttpStatusCode.NotFound),
        ("GET", "/api/v1/admin/customers/{unknown}/orders", "customers.read", HttpStatusCode.NotFound),
        ("GET", "/api/v1/admin/customers/{unknown}/rewards/ledger", "customers.read", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/customers/{unknown}/rewards/adjustments", "rewards.adjust", HttpStatusCode.BadRequest), // No Idempotency-Key.
        ("POST", "/api/v1/admin/customers/{unknown}/block", "customers.manage", HttpStatusCode.BadRequest),
        ("POST", "/api/v1/admin/customers/{unknown}/unblock", "customers.manage", HttpStatusCode.NotFound),
    ];

    private static readonly Dictionary<string, string[]> Granted = new()
    {
        ["SuperAdmin"] = ["customers.read", "customers.manage", "rewards.adjust"],
        ["CatalogManager"] = [],
        ["OrdersManager"] = ["customers.read", "customers.manage"],
        ["MarketingManager"] = ["customers.read", "rewards.adjust"],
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
    public async Task EachSeededRole_GetsExactlyTheCustomerEndpointsItsPermissionsAllow(string role)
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

    [Fact]
    public async Task CustomersReadAlone_ListsTheCustomersOrders_WithoutOrdersRead()
    {
        var super = await factory.SuperAdminClientAsync();
        var create = await super.PostAsync(
            "/api/v1/admin/roles",
            System.Net.Http.Json.JsonContent.Create(new { name = "CustomersOnly-" + Guid.NewGuid().ToString("N")[..8], permissions = new[] { "customers.read" } }),
            Ct);
        var roleName = (await create.JsonAsync()).GetProperty("name").GetString()!;
        var client = await factory.AdminClientAsync(roleName);
        var customer = await factory.SignInCompleteCustomerAsync();

        (await client.GetAsync($"/api/v1/admin/customers/{customer.CustomerId}/orders", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await client.GetAsync("/api/v1/admin/orders", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "common.forbidden");
    }
}
