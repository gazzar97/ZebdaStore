using System.Net;
using System.Net.Http.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 22: role management and the permission catalogue.</summary>
[Collection(ApiCollection.Name)]
public class AdminRolesTests(ZebdaApiFactory factory)
{
    private const string Roles = "/api/v1/admin/roles";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> SuperAdminAsync() => factory.Client((await factory.SignInSuperAdminAsync()).AccessToken);

    [Fact]
    public async Task CreateCustomRole_GetUpdateDelete()
    {
        var client = await SuperAdminAsync();
        var name = "Support-" + Guid.NewGuid().ToString("N")[..8];

        var create = await client.PostAsJsonAsync(Roles, new { name, description = "خدمة العملاء", permissions = new[] { "orders.read", "customers.read", "orders.read" } }, Ct);

        create.StatusCode.ShouldBe(HttpStatusCode.Created, await create.Content.ReadAsStringAsync(Ct));
        var role = await create.JsonAsync();
        var id = role.GetProperty("id").GetGuid();
        role.GetProperty("isSystem").GetBoolean().ShouldBeFalse();
        role.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()).ShouldBe(["orders.read", "customers.read"]);
        create.Headers.Location!.ToString().ShouldBe($"{Roles}/{id}");

        var get = await client.GetAsync($"{Roles}/{id}", Ct);
        get.StatusCode.ShouldBe(HttpStatusCode.OK);
        var update = await client.SendJsonAsync(HttpMethod.Put, $"{Roles}/{id}", new { name = name + "-x", permissions = new[] { "orders.read" } }, get.ETag());
        update.StatusCode.ShouldBe(HttpStatusCode.OK, await update.Content.ReadAsStringAsync(Ct));
        (await update.JsonAsync()).GetProperty("name").GetString().ShouldBe(name + "-x");
        await (await client.SendJsonAsync(HttpMethod.Put, $"{Roles}/{id}", new { name, permissions = new[] { "orders.read" } }, get.ETag()))
            .ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");
        await (await client.SendJsonAsync(HttpMethod.Put, $"{Roles}/{id}", new { name, permissions = new[] { "orders.read" } }))
            .ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "common.precondition_required");

        (await client.DeleteAsync($"{Roles}/{id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await (await client.GetAsync($"{Roles}/{id}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task UnknownPermission_Returns400()
    {
        var client = await SuperAdminAsync();

        var response = await client.PostAsJsonAsync(Roles, new { name = "Bad-" + Guid.NewGuid().ToString("N")[..8], permissions = new[] { "orders.read", "orders.delete_everything" } }, Ct);

        (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors").EnumerateObject()
            .ShouldContain(e => e.Name.StartsWith("permissions", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DuplicateName_AnyCase_Returns409()
    {
        var client = await SuperAdminAsync();

        var response = await client.PostAsJsonAsync(Roles, new { name = "superadmin", permissions = new[] { "orders.read" } }, Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "admin.role_name_taken");
    }

    [Fact]
    public async Task SystemRoles_AreLocked()
    {
        var client = await SuperAdminAsync();
        var superAdmin = await factory.RoleIdAsync("SuperAdmin");
        var catalog = await factory.RoleIdAsync("CatalogManager");
        var superEtag = (await client.GetAsync($"{Roles}/{superAdmin}", Ct)).ETag();
        var catalogGet = await client.GetAsync($"{Roles}/{catalog}", Ct);
        var catalogPermissions = (await catalogGet.JsonAsync()).GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).ToArray();

        await (await client.SendJsonAsync(HttpMethod.Put, $"{Roles}/{catalog}", new { name = "Catalog", permissions = catalogPermissions }, catalogGet.ETag()))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "admin.role_locked");
        await (await client.SendJsonAsync(HttpMethod.Put, $"{Roles}/{superAdmin}", new { name = "SuperAdmin", permissions = new[] { "orders.read" } }, superEtag))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict, "admin.role_locked");
        await (await client.DeleteAsync($"{Roles}/{catalog}", Ct)).ShouldBeProblemAsync(HttpStatusCode.Conflict, "admin.role_locked");

        // A system role other than SuperAdmin keeps its name but may change permissions.
        var edited = await client.SendJsonAsync(HttpMethod.Put, $"{Roles}/{catalog}", new { name = "CatalogManager", description = "مدير المنتجات", permissions = catalogPermissions }, catalogGet.ETag());
        edited.StatusCode.ShouldBe(HttpStatusCode.OK, await edited.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task DeletingARoleWithUsers_Returns409()
    {
        var client = await SuperAdminAsync();
        var create = await client.PostAsJsonAsync(Roles, new { name = "Used-" + Guid.NewGuid().ToString("N")[..8], permissions = new[] { "orders.read" } }, Ct);
        var role = await create.JsonAsync();
        await factory.CreateAdminAsync([role.GetProperty("name").GetString()!]);

        var response = await client.DeleteAsync($"{Roles}/{role.GetProperty("id").GetGuid()}", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "admin.role_in_use");
        var list = await (await client.GetAsync(Roles, Ct)).JsonAsync();
        list.EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == role.GetProperty("id").GetGuid()).GetProperty("userCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task Permissions_ReturnsTheCatalogueInDocumentOrder_WithArabicLabels()
    {
        var client = await SuperAdminAsync();

        var body = await (await client.GetAsync("/api/v1/admin/permissions", Ct)).JsonAsync();

        var items = body.EnumerateArray().ToList();
        items.Select(p => p.GetProperty("key").GetString()).ShouldBe(
        [
            "catalog.read", "catalog.write", "catalog.pricing", "catalog.stock", "orders.read", "orders.status", "orders.cancel",
            "customers.read", "customers.pii", "customers.manage", "rewards.adjust", "marketing.read", "marketing.write",
            "marketing.publish", "reports.read", "reports.export", "settings.read", "settings.write", "admins.manage", "audit.read",
        ]);
        items[0].GetProperty("group").GetString().ShouldBe("المنتجات");
        items[0].GetProperty("description").GetString().ShouldBe("عرض المنتجات والأقسام");
        items[^1].GetProperty("group").GetString().ShouldBe("المستخدمون");
        items[^1].GetProperty("description").GetString().ShouldBe("عرض سجل العمليات");
        items[8].GetProperty("description").GetString().ShouldBe("عرض أرقام الهواتف والعناوين كاملة");
    }
}
