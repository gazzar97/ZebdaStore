using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Pricing;

/// <summary>P3 AC 14: seeded role × P3 admin endpoint matrix (docs/09 §2).</summary>
[Collection(ApiCollection.Name)]
public class PricingRbacTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Roles = ["SuperAdmin", "CatalogManager", "OrdersManager", "MarketingManager"];

    /// <summary>(method, url, permission, status when permitted). Unknown ids, empty bodies or a missing If-Match keep the calls side-effect free.</summary>
    private static readonly (string Method, string Url, string Permission, HttpStatusCode Allowed)[] Endpoints =
    [
        ("GET", "/api/v1/admin/promotions", "marketing.read", HttpStatusCode.OK),
        ("GET", "/api/v1/admin/promotions/{unknown}", "marketing.read", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/promotions", "marketing.write", HttpStatusCode.BadRequest),
        ("PUT", "/api/v1/admin/promotions/{unknown}", "marketing.write", HttpStatusCode.BadRequest),
        ("POST", "/api/v1/admin/promotions/{unknown}/activate", "marketing.publish", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/promotions/{unknown}/pause", "marketing.publish", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/promotions/{unknown}/end", "marketing.publish", HttpStatusCode.NotFound),
        ("GET", "/api/v1/admin/promo-codes", "marketing.read", HttpStatusCode.OK),
        ("GET", "/api/v1/admin/promo-codes/{unknown}", "marketing.read", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/promo-codes", "marketing.write", HttpStatusCode.BadRequest),
        ("PUT", "/api/v1/admin/promo-codes/{unknown}", "marketing.write", HttpStatusCode.BadRequest),
        ("POST", "/api/v1/admin/promo-codes/{unknown}/activate", "marketing.publish", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/promo-codes/{unknown}/pause", "marketing.publish", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/promo-codes/{unknown}/end", "marketing.publish", HttpStatusCode.NotFound),
        ("GET", "/api/v1/admin/settings", "settings.read", HttpStatusCode.OK),
        ("PUT", "/api/v1/admin/settings/delivery", "settings.write", HttpStatusCode.PreconditionRequired),
        ("PUT", "/api/v1/admin/settings/discount-cap", "settings.write", HttpStatusCode.PreconditionRequired),
        ("PUT", "/api/v1/admin/settings/otp", "settings.write", HttpStatusCode.BadRequest),
        ("PUT", "/api/v1/admin/settings/rewards", "settings.write", HttpStatusCode.BadRequest),
    ];

    private static readonly Dictionary<string, string[]> Granted = new()
    {
        ["SuperAdmin"] = ["marketing.read", "marketing.write", "marketing.publish", "settings.read", "settings.write"],
        ["CatalogManager"] = ["settings.read"],
        ["OrdersManager"] = ["settings.read"],
        ["MarketingManager"] = ["marketing.read", "marketing.write", "marketing.publish", "settings.read"],
    };

    private static HttpRequestMessage Build(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url.Replace("{unknown}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal));
        if (method is "POST" or "PUT" && !url.EndsWith("activate", StringComparison.Ordinal) && !url.EndsWith("pause", StringComparison.Ordinal) && !url.EndsWith("end", StringComparison.Ordinal))
        {
            request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        }

        return request;
    }

    public static TheoryData<string> RoleNames => new(Roles);

    [Theory]
    [MemberData(nameof(RoleNames))]
    public async Task EachSeededRole_GetsExactlyThePricingEndpointsItsPermissionsAllow(string role)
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
    public async Task CustomerTokenOrNoToken_Gets401OnEveryPricingAdminEndpoint()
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
