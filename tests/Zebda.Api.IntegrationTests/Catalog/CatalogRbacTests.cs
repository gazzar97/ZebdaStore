using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Catalog;

/// <summary>AC 18: seeded role × P2 admin endpoint matrix (docs/09 §2).</summary>
[Collection(ApiCollection.Name)]
public class CatalogRbacTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Roles = ["SuperAdmin", "CatalogManager", "OrdersManager", "MarketingManager"];

    /// <summary>(method, url, required permissions, status when permitted). Unknown ids or empty bodies keep the calls side-effect free.</summary>
    private static readonly (string Method, string Url, string[] Permissions, HttpStatusCode Allowed)[] Endpoints =
    [
        ("GET", "/api/v1/admin/categories", ["catalog.read"], HttpStatusCode.OK),
        ("GET", "/api/v1/admin/categories/{unknown}", ["catalog.read"], HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/categories", ["catalog.write"], HttpStatusCode.BadRequest),
        ("PUT", "/api/v1/admin/categories/{unknown}", ["catalog.write"], HttpStatusCode.BadRequest),
        ("POST", "/api/v1/admin/categories/{unknown}/activate", ["catalog.write"], HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/categories/{unknown}/deactivate", ["catalog.write"], HttpStatusCode.NotFound),
        ("PUT", "/api/v1/admin/categories/order", ["catalog.write"], HttpStatusCode.BadRequest),
        ("GET", "/api/v1/admin/products", ["catalog.read"], HttpStatusCode.OK),
        ("GET", "/api/v1/admin/products/{unknown}", ["catalog.read"], HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/products", ["catalog.write"], HttpStatusCode.BadRequest),
        ("PUT", "/api/v1/admin/products/{unknown}", ["catalog.write"], HttpStatusCode.BadRequest),
        ("POST", "/api/v1/admin/products/{unknown}/activate", ["catalog.write"], HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/products/{unknown}/deactivate", ["catalog.write"], HttpStatusCode.NotFound),
        ("PUT", "/api/v1/admin/products/{unknown}/images", ["catalog.write"], HttpStatusCode.BadRequest),
        ("POST", "/api/v1/admin/products/{unknown}/variants", ["catalog.write", "catalog.pricing"], HttpStatusCode.BadRequest),
        ("GET", "/api/v1/admin/variants/{unknown}", ["catalog.read"], HttpStatusCode.NotFound),
        ("PUT", "/api/v1/admin/variants/{unknown}", ["catalog.write"], HttpStatusCode.BadRequest),
        ("POST", "/api/v1/admin/variants/{unknown}/activate", ["catalog.write"], HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/variants/{unknown}/deactivate", ["catalog.write"], HttpStatusCode.NotFound),
        ("PUT", "/api/v1/admin/variants/{unknown}/price", ["catalog.pricing"], HttpStatusCode.BadRequest),
        ("POST", "/api/v1/admin/variants/{unknown}/stock-adjustments", ["catalog.stock"], HttpStatusCode.BadRequest),
        ("GET", "/api/v1/admin/variants/{unknown}/stock-movements", ["catalog.read"], HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/images", ["catalog.write"], HttpStatusCode.BadRequest),
    ];

    private static readonly Dictionary<string, string[]> Granted = new()
    {
        ["SuperAdmin"] = ["catalog.read", "catalog.write", "catalog.pricing", "catalog.stock"],
        ["CatalogManager"] = ["catalog.read", "catalog.write", "catalog.pricing", "catalog.stock"],
        ["OrdersManager"] = ["catalog.read", "catalog.stock"],
        ["MarketingManager"] = ["catalog.read"],
    };

    private static HttpRequestMessage Build(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url.Replace("{unknown}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal));
        if (url.EndsWith("/images", StringComparison.Ordinal) && method == "POST")
        {
            request.Content = new MultipartFormDataContent { { new StringContent("x"), "other" } };
        }
        else if (method is "POST" or "PUT" && !url.EndsWith("activate", StringComparison.Ordinal))
        {
            request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        }

        return request;
    }

    public static TheoryData<string> RoleNames => new(Roles);

    [Theory]
    [MemberData(nameof(RoleNames))]
    public async Task EachSeededRole_GetsExactlyTheCatalogEndpointsItsPermissionsAllow(string role)
    {
        var client = await factory.AdminClientAsync(role);
        var failures = new List<string>();

        foreach (var (method, url, permissions, allowed) in Endpoints)
        {
            using var request = Build(method, url);
            if (url.EndsWith("stock-adjustments", StringComparison.Ordinal))
            {
                request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
            }

            var response = await client.SendAsync(request, Ct);
            var expected = permissions.All(Granted[role].Contains) ? allowed : HttpStatusCode.Forbidden;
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
    public async Task CustomerTokenOrNoToken_Gets401OnEveryCatalogAdminEndpoint()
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
}
