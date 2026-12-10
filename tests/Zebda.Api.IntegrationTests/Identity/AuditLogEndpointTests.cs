using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 23: admin writes are audited without secrets and <c>GET /admin/audit-logs</c> filters and pages.</summary>
[Collection(ApiCollection.Name)]
public class AuditLogEndpointTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] SecretNames = ["passwordHash", "totpSecretEncrypted", "codeHash", "tokenHash", "password_hash", "token_hash", "code_hash"];

    [Fact]
    public async Task AdminWrites_AreAuditedWithActorAndIp_AndTheEndpointFilters()
    {
        var session = await factory.SignInSuperAdminAsync();
        var client = factory.Client(session.AccessToken, ip: "198.51.100.7");
        var from = factory.Clock.GetUtcNow().AddSeconds(-1);

        var role = await (await client.PostAsJsonAsync("/api/v1/admin/roles", new { name = "Audited-" + Guid.NewGuid().ToString("N")[..8], permissions = new[] { "orders.read" } }, Ct)).JsonAsync();
        var roleId = role.GetProperty("id").GetGuid();
        var created = await (await client.PostAsJsonAsync("/api/v1/admin/admin-users", new { email = $"audited-{Guid.NewGuid():N}@zebda.test", fullName = "موظف", roleIds = new[] { roleId } }, Ct)).JsonAsync();
        var userId = created.GetProperty("adminUser").GetProperty("id").GetGuid();
        (await client.PostAsync($"/api/v1/admin/admin-users/{userId}/reset-password", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.DeleteAsync($"/api/v1/admin/admin-users/{userId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var to = factory.Clock.GetUtcNow().AddSeconds(1);

        var rows = await factory.QueryAsync(
            $"SELECT action, entity_type, entity_id, ip FROM platform.audit_logs WHERE admin_user_id = '{session.Account.Id}'",
            r => (Action: r.GetString(0), EntityType: r.GetString(1), EntityId: r.GetString(2), Ip: r.IsDBNull(3) ? null : r.GetString(3)));
        rows.ShouldContain(r => r.Action == "admin_role.create" && r.EntityType == "admin_role" && r.EntityId == roleId.ToString());
        rows.ShouldContain(r => r.Action == "admin_role_permission.create");
        rows.ShouldContain(r => r.Action == "admin_user.create" && r.EntityId == userId.ToString());
        rows.ShouldContain(r => r.Action == "admin_user_role.create");
        rows.Count(r => r.Action == "admin_user.update" && r.EntityId == userId.ToString()).ShouldBeGreaterThanOrEqualTo(2);
        rows.ShouldAllBe(r => r.Ip == "198.51.100.7");

        var url = $"/api/v1/admin/audit-logs?adminUserId={session.Account.Id}&entityType=admin_user&action=admin_user.update"
            + $"&from={Uri.EscapeDataString(from.UtcDateTime.ToString("O"))}&to={Uri.EscapeDataString(to.UtcDateTime.ToString("O"))}&pageSize=1";
        var page = await (await client.GetAsync(url, Ct)).JsonAsync();
        page.GetProperty("totalCount").GetInt32().ShouldBe(rows.Count(r => r.Action == "admin_user.update"));
        var entry = page.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        entry.GetProperty("adminEmail").GetString().ShouldBe(session.Account.Email);
        entry.GetProperty("adminFullName").GetString().ShouldBe("مسؤول تجربة");
        entry.GetProperty("before").ValueKind.ShouldBe(JsonValueKind.Object);
        entry.GetProperty("after").ValueKind.ShouldBe(JsonValueKind.Object);
        entry.GetProperty("after").GetProperty("isActive").GetBoolean().ShouldBeFalse(); // newest first: the deactivation

        var second = await (await client.GetAsync(url + "&page=2", Ct)).JsonAsync();
        second.GetProperty("items").EnumerateArray().Single().GetProperty("createdAt").GetDateTime()
            .ShouldBeLessThanOrEqualTo(entry.GetProperty("createdAt").GetDateTime());

        var outside = await (await client.GetAsync($"/api/v1/admin/audit-logs?adminUserId={session.Account.Id}&to={Uri.EscapeDataString(from.UtcDateTime.ToString("O"))}", Ct)).JsonAsync();
        outside.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task InvalidFilters_Return400()
    {
        var session = await factory.SignInSuperAdminAsync();
        var client = factory.Client(session.AccessToken);

        await (await client.GetAsync("/api/v1/admin/audit-logs?from=2026-12-10T10:00:00Z&to=2026-12-10T09:00:00Z", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        await (await client.GetAsync("/api/v1/admin/audit-logs?page=0", Ct)).ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
    }

    [Fact]
    public async Task PasswordChangeAndLogin_AreAuditedWithoutSecrets()
    {
        var account = await factory.CreateAdminAsync(["CatalogManager"], mustChangePassword: true);
        var session = await factory.SignInAdminAsync(account);
        (await factory.Client(session.AccessToken).PutAsJsonAsync("/api/v1/admin/me/password", new { currentPassword = account.Password, newPassword = "Audit-Change-2026" }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var rows = await factory.QueryAsync(
            $"SELECT coalesce(before::text, '') || coalesce(after::text, '') FROM platform.audit_logs WHERE entity_id = '{account.Id}'",
            r => r.GetString(0));
        rows.ShouldNotBeEmpty();
        rows.ShouldAllBe(r => r.Contains("mustChangePassword"));
        AssertNoSecrets(rows);
    }

    /// <summary>Runs last in this class but checks every audit row written so far by the whole suite.</summary>
    [Fact]
    public async Task NoAuditRow_ContainsSecrets()
    {
        // Make sure at least the admin flows above ran in this process.
        await factory.Client((await factory.SignInSuperAdminAsync()).AccessToken)
            .PostAsJsonAsync("/api/v1/admin/roles", new { name = "Secretless-" + Guid.NewGuid().ToString("N")[..8], permissions = new[] { "orders.read" } }, Ct);

        var rows = await factory.QueryAsync(
            "SELECT coalesce(before::text, '') || coalesce(after::text, '') FROM platform.audit_logs",
            r => r.GetString(0));

        rows.ShouldNotBeEmpty();
        AssertNoSecrets(rows);
    }

    private static void AssertNoSecrets(IEnumerable<string> rows)
    {
        foreach (var row in rows)
        {
            foreach (var secret in SecretNames)
            {
                row.ShouldNotContain(secret, Case.Insensitive);
            }

            row.ShouldNotContain("AQAAAA"); // ASP.NET Core Identity v3 hash prefix
        }
    }
}
