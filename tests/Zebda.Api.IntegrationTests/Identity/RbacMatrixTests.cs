using System.Net;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 20: seeded role × P1 admin endpoint matrix (docs/09 §2).</summary>
[Collection(ApiCollection.Name)]
public class RbacMatrixTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Roles = ["SuperAdmin", "CatalogManager", "OrdersManager", "MarketingManager"];

    /// <summary>(method, url, required permission or null for any admin, status when permitted).</summary>
    private static readonly (string Method, string Url, string? Permission, HttpStatusCode Allowed)[] Endpoints =
    [
        ("GET", "/api/v1/admin/me", null, HttpStatusCode.OK),
        ("GET", "/api/v1/admin/admin-users", "admins.manage", HttpStatusCode.OK),
        ("GET", "/api/v1/admin/admin-users/{unknown}", "admins.manage", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/admin-users", "admins.manage", HttpStatusCode.BadRequest),
        ("PUT", "/api/v1/admin/admin-users/{unknown}", "admins.manage", HttpStatusCode.BadRequest),
        ("DELETE", "/api/v1/admin/admin-users/{unknown}", "admins.manage", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/admin-users/{unknown}/reset-password", "admins.manage", HttpStatusCode.NotFound),
        ("GET", "/api/v1/admin/roles", "admins.manage", HttpStatusCode.OK),
        ("GET", "/api/v1/admin/roles/{unknown}", "admins.manage", HttpStatusCode.NotFound),
        ("POST", "/api/v1/admin/roles", "admins.manage", HttpStatusCode.BadRequest),
        ("PUT", "/api/v1/admin/roles/{unknown}", "admins.manage", HttpStatusCode.BadRequest),
        ("DELETE", "/api/v1/admin/roles/{unknown}", "admins.manage", HttpStatusCode.NotFound),
        ("GET", "/api/v1/admin/permissions", "admins.manage", HttpStatusCode.OK),
        ("GET", "/api/v1/admin/audit-logs", "audit.read", HttpStatusCode.OK),
    ];

    private static readonly Dictionary<string, string[]> Granted = new()
    {
        ["SuperAdmin"] = ["admins.manage", "audit.read"],
        ["CatalogManager"] = [],
        ["OrdersManager"] = [],
        ["MarketingManager"] = [],
    };

    private static HttpRequestMessage Build(string method, string url)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url.Replace("{unknown}", Guid.CreateVersion7().ToString(), StringComparison.Ordinal));
        if (method is "POST" or "PUT")
        {
            // An empty JSON object: permitted callers get a validation error, others a 403 before validation.
            request.Content = new StringContent("{}", System.Text.Encoding.UTF8, "application/json");
        }

        return request;
    }

    public static TheoryData<string> RoleNames => new(Roles);

    [Theory]
    [MemberData(nameof(RoleNames))]
    public async Task EachSeededRole_GetsExactlyTheEndpointsItsPermissionsAllow(string role)
    {
        var session = await factory.SignInAdminAsync(await factory.CreateAdminAsync([role]));
        var client = factory.Client(session.AccessToken);
        var failures = new List<string>();

        foreach (var (method, url, permission, allowed) in Endpoints)
        {
            var response = await client.SendAsync(Build(method, url), Ct);
            var expected = permission is null || Granted[role].Contains(permission) ? allowed : HttpStatusCode.Forbidden;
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
    public async Task CustomerTokenOrNoToken_Gets401OnEveryAdminEndpoint()
    {
        var customer = await factory.SignInCompleteCustomerAsync();

        foreach (var client in new[] { factory.Client(customer.AccessToken), factory.Client() })
        {
            foreach (var (method, url, _, _) in Endpoints)
            {
                var response = await client.SendAsync(Build(method, url), Ct);
                await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
            }
        }
    }

    [Fact]
    public async Task CustomRoleWithAuditRead_CanReadTheAuditLogOnly()
    {
        var admin = await factory.SignInSuperAdminAsync();
        var create = await factory.Client(admin.AccessToken).PostAsync(
            "/api/v1/admin/roles",
            System.Net.Http.Json.JsonContent.Create(new { name = "Auditor-" + Guid.NewGuid().ToString("N")[..8], permissions = new[] { "audit.read" } }),
            Ct);
        var roleName = (await create.JsonAsync()).GetProperty("name").GetString()!;
        var auditor = await factory.SignInAdminAsync(await factory.CreateAdminAsync([roleName]));
        var client = factory.Client(auditor.AccessToken);

        (await client.GetAsync("/api/v1/admin/audit-logs", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await client.GetAsync("/api/v1/admin/admin-users", Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "common.forbidden");
    }
}
