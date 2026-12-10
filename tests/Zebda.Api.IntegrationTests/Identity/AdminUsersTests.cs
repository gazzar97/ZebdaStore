using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Infrastructure.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 21: admin user management (temporary passwords, ETag/If-Match, session revocation, last admin manager).</summary>
[Collection(ApiCollection.Name)]
public class AdminUsersTests(ZebdaApiFactory factory)
{
    private const string Users = "/api/v1/admin/admin-users";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, AdminSession Session)> SuperAdminAsync()
    {
        var session = await factory.SignInSuperAdminAsync();
        return (factory.Client(session.AccessToken), session);
    }

    private async Task<(Guid Id, string Email, string TemporaryPassword, string ETag)> CreateAsync(HttpClient client, params string[] roles)
    {
        var roleIds = new List<Guid>();
        foreach (var role in roles)
        {
            roleIds.Add(await factory.RoleIdAsync(role));
        }

        var email = $"new-{Guid.NewGuid():N}@zebda.test";
        var response = await client.PostAsJsonAsync(Users, new { email, fullName = "موظف جديد", roleIds }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.JsonAsync();
        var id = body.GetProperty("adminUser").GetProperty("id").GetGuid();
        response.Headers.Location!.ToString().ShouldBe($"{Users}/{id}");
        return (id, email, body.GetProperty("temporaryPassword").GetString()!, response.ETag());
    }

    [Fact]
    public async Task Create_ReturnsAOneTimeTemporaryPassword_ThatForcesAPasswordChange()
    {
        var (client, _) = await SuperAdminAsync();

        var (id, email, temporaryPassword, _) = await CreateAsync(client, "OrdersManager");

        temporaryPassword.Length.ShouldBe(16);
        var login = await factory.AdminLoginAsync(email, temporaryPassword);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await login.JsonAsync()).GetProperty("admin").GetProperty("mustChangePassword").GetBoolean().ShouldBeTrue();

        var get = await client.GetAsync($"{Users}/{id}", Ct);
        (await get.Content.ReadAsStringAsync(Ct)).ShouldNotContain(temporaryPassword);
    }

    [Fact]
    public async Task DuplicateEmail_AnyCase_Returns409()
    {
        var (client, _) = await SuperAdminAsync();
        var (_, email, _, _) = await CreateAsync(client, "OrdersManager");

        var response = await client.PostAsJsonAsync(Users, new { email = email.ToUpperInvariant(), fullName = "مكرر", roleIds = Array.Empty<Guid>() }, Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "admin.email_taken");
    }

    [Fact]
    public async Task Create_WithInvalidInput_Returns400()
    {
        var (client, _) = await SuperAdminAsync();

        var response = await client.PostAsJsonAsync(Users, new { email = "bad", fullName = "", roleIds = new[] { Guid.CreateVersion7() } }, Ct);

        var errors = (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors");
        errors.TryGetProperty("email", out _).ShouldBeTrue();
        errors.TryGetProperty("fullName", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task Update_RequiresIfMatch_RejectsStaleVersions_AndReturnsANewETag()
    {
        var (client, _) = await SuperAdminAsync();
        var (id, _, _, createdETag) = await CreateAsync(client, "OrdersManager");
        var get = await client.GetAsync($"{Users}/{id}", Ct);
        get.StatusCode.ShouldBe(HttpStatusCode.OK);
        var etag = get.ETag();
        etag.ShouldBe(createdETag);
        var body = new { fullName = "اسم معدل", roleIds = new[] { await factory.RoleIdAsync("CatalogManager") }, isActive = true };

        await (await client.SendJsonAsync(HttpMethod.Put, $"{Users}/{id}", body)).ShouldBeProblemAsync(HttpStatusCode.PreconditionRequired, "common.precondition_required");
        await (await client.SendJsonAsync(HttpMethod.Put, $"{Users}/{id}", body, "W/\"1\"")).ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");

        var updated = await client.SendJsonAsync(HttpMethod.Put, $"{Users}/{id}", body, etag);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK, await updated.Content.ReadAsStringAsync(Ct));
        updated.ETag().ShouldNotBe(etag);
        var json = await updated.JsonAsync();
        json.GetProperty("fullName").GetString().ShouldBe("اسم معدل");
        json.GetProperty("roles").EnumerateArray().Single().GetProperty("name").GetString().ShouldBe("CatalogManager");

        var stale = await client.SendJsonAsync(HttpMethod.Put, $"{Users}/{id}", body, etag);
        var problem = await stale.ShouldBeProblemAsync(HttpStatusCode.PreconditionFailed, "common.precondition_failed");
        problem.GetProperty("title").GetString().ShouldBe("تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى");
    }

    [Fact]
    public async Task UnknownUser_Returns404()
    {
        var (client, _) = await SuperAdminAsync();

        await (await client.GetAsync($"{Users}/{Guid.CreateVersion7()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await client.DeleteAsync($"{Users}/{Guid.CreateVersion7()}", Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
        await (await client.PostAsync($"{Users}/{Guid.CreateVersion7()}/reset-password", null, Ct)).ShouldBeProblemAsync(HttpStatusCode.NotFound, "common.not_found");
    }

    [Fact]
    public async Task Deactivation_ByPutOrDelete_RevokesSessions()
    {
        var (client, _) = await SuperAdminAsync();
        var viaPut = await factory.SignInAdminAsync(await factory.CreateAdminAsync(["OrdersManager"]));
        var viaDelete = await factory.SignInAdminAsync(await factory.CreateAdminAsync(["OrdersManager"]));

        var etag = (await client.GetAsync($"{Users}/{viaPut.Account.Id}", Ct)).ETag();
        var put = await client.SendJsonAsync(HttpMethod.Put, $"{Users}/{viaPut.Account.Id}", new { fullName = "موقوف", roleIds = new[] { await factory.RoleIdAsync("OrdersManager") }, isActive = false }, etag);
        put.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.DeleteAsync($"{Users}/{viaDelete.Account.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        foreach (var session in new[] { viaPut, viaDelete })
        {
            await (await factory.AdminRefreshAsync(session.RefreshToken)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
            await (await factory.Client(session.AccessToken).GetAsync("/api/v1/admin/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
        }
    }

    [Fact]
    public async Task ResetPassword_RevokesSessions_ClearsLockout_AndForcesAChange()
    {
        var (client, _) = await SuperAdminAsync();
        var target = await factory.SignInAdminAsync(await factory.CreateAdminAsync(["OrdersManager"]));
        for (var i = 0; i < 5; i++)
        {
            await factory.AdminLoginAsync(target.Account.Email, "Wrong-Password-123");
        }

        var response = await client.PostAsync($"{Users}/{target.Account.Id}/reset-password", null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var temporaryPassword = (await response.JsonAsync()).GetProperty("temporaryPassword").GetString()!;
        temporaryPassword.Length.ShouldBe(16);
        await (await factory.AdminRefreshAsync(target.RefreshToken)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        await using (var db = factory.CreateDbContext())
        {
            var admin = await db.AdminUsers.SingleAsync(a => a.Id == target.Account.Id, Ct);
            admin.MustChangePassword.ShouldBeTrue();
            admin.LockoutUntil.ShouldBeNull();
            admin.FailedLoginCount.ShouldBe(0);
        }

        var login = await factory.AdminLoginAsync(target.Account.Email, temporaryPassword);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task List_FiltersAndPages()
    {
        var (client, _) = await SuperAdminAsync();
        var (id, email, _, _) = await CreateAsync(client, "OrdersManager");

        var body = await (await client.GetAsync($"{Users}?q={Uri.EscapeDataString(email[..12])}&isActive=true&page=1&pageSize=5", Ct)).JsonAsync();

        body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ShouldContain(id);
        body.GetProperty("pageSize").GetInt32().ShouldBe(5);
        body.GetProperty("totalCount").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
        await (await client.GetAsync($"{Users}?pageSize=101", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
    }

    [Fact]
    public async Task LastActiveAdminManager_CannotBeDeactivatedOrDemoted()
    {
        var connectionString = await factory.CreateDatabaseAsync("last_admin_manager");
        await using var fresh = factory.WithWebHostBuilder(b => b.UseSetting("ConnectionStrings:Zebda", connectionString));
        _ = fresh.Server;
        await using (var scope = fresh.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IdentitySeeder>().SeedAsync(Ct);
        }

        var anonymous = fresh.CreateClient();
        var login = await anonymous.PostAsJsonAsync("/api/v1/admin/auth/login", new { email = ZebdaApiFactory.BootstrapEmail, password = ZebdaApiFactory.BootstrapPassword }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var loginBody = await login.JsonAsync();
        var bootstrapId = loginBody.GetProperty("admin").GetProperty("id").GetGuid();
        var client = fresh.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", loginBody.GetProperty("accessToken").GetString());
        (await client.PutAsJsonAsync("/api/v1/admin/me/password", new { currentPassword = ZebdaApiFactory.BootstrapPassword, newPassword = "Owner-Changed-2026" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deactivate = await client.DeleteAsync($"{Users}/{bootstrapId}", Ct);
        var problem = await deactivate.ShouldBeProblemAsync(HttpStatusCode.Conflict, "admin.last_admin_manager");
        problem.GetProperty("title").GetString().ShouldBe("يجب أن يبقى مستخدم نشط واحد على الأقل بصلاحية إدارة المستخدمين");

        var roles = (await (await client.GetAsync("/api/v1/admin/roles", Ct)).JsonAsync()).EnumerateArray().ToDictionary(r => r.GetProperty("name").GetString()!, r => r.GetProperty("id").GetGuid());
        var get = await client.GetAsync($"{Users}/{bootstrapId}", Ct);
        var demote = await client.SendJsonAsync(HttpMethod.Put, $"{Users}/{bootstrapId}", new { fullName = "المالك", roleIds = new[] { roles["CatalogManager"] }, isActive = true }, get.ETag());
        await demote.ShouldBeProblemAsync(HttpStatusCode.Conflict, "admin.last_admin_manager");
        var selfDeactivate = await client.SendJsonAsync(HttpMethod.Put, $"{Users}/{bootstrapId}", new { fullName = "المالك", roleIds = new[] { roles["SuperAdmin"] }, isActive = false }, get.ETag());
        await selfDeactivate.ShouldBeProblemAsync(HttpStatusCode.Conflict, "admin.last_admin_manager");

        // Nothing changed: the admin still manages users.
        (await client.GetAsync(Users, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        await using var db = ZebdaApiFactory.CreateDbContext(connectionString);
        var admin = await db.AdminUsers.Include(a => a.Roles).SingleAsync(a => a.Id == bootstrapId, Ct);
        admin.IsActive.ShouldBeTrue();
        admin.Roles.ShouldHaveSingleItem().RoleId.ShouldBe(roles["SuperAdmin"]);

        // With a second manager, the first one can be deactivated.
        var create = await client.PostAsJsonAsync(Users, new { email = "second@zebda.test", fullName = "مدير ثان", roleIds = new[] { roles["SuperAdmin"] } }, Ct);
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var secondId = (await create.JsonAsync()).GetProperty("adminUser").GetProperty("id").GetGuid();
        (await client.DeleteAsync($"{Users}/{secondId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }
}
