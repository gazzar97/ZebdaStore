using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 18–19: admin refresh (idle/absolute), logout, password change and the pending-change gate.</summary>
[Collection(ApiCollection.Name)]
public class AdminSessionTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<string> RefreshTokenOf(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.JsonAsync()).GetProperty("refreshToken").GetString()!;
    }

    [Fact]
    public async Task Refresh_Rotates_AndReuseRevokesTheFamily()
    {
        var session = await factory.SignInAdminAsync(await factory.CreateAdminAsync(["OrdersManager"]));

        var rotated = await RefreshTokenOf(await factory.AdminRefreshAsync(session.RefreshToken));

        await (await factory.AdminRefreshAsync(session.RefreshToken)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        await (await factory.AdminRefreshAsync(rotated)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
    }

    [Fact]
    public async Task RefreshToken_IsRefused30MinutesAfterIssue()
    {
        var session = await factory.SignInAdminAsync(await factory.CreateAdminAsync(["OrdersManager"]));
        using (factory.Clock.Travel(TimeSpan.FromMinutes(29)))
        {
            (await factory.AdminRefreshAsync(session.RefreshToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var other = await factory.SignInAdminAsync(session.Account);
        using (factory.Clock.Travel(TimeSpan.FromMinutes(31)))
        {
            await (await factory.AdminRefreshAsync(other.RefreshToken)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        }
    }

    [Fact]
    public async Task Session_EndsTwelveHoursAfterLogin_EvenWithActivity()
    {
        var session = await factory.SignInAdminAsync(await factory.CreateAdminAsync(["OrdersManager"]));
        var token = session.RefreshToken;
        var loginAt = DateTimeOffset.UtcNow;
        try
        {
            for (var i = 0; i < 35; i++)
            {
                factory.Clock.Advance(TimeSpan.FromMinutes(20));
                var response = await factory.AdminRefreshAsync(token);
                token = await RefreshTokenOf(response);
            }

            // 11 h 40 min: the last token expires at the session end (12 h), not 30 min later.
            var body = await (await factory.AdminRefreshAsync(token)).JsonAsync();
            token = body.GetProperty("refreshToken").GetString()!;
            var expiresAt = body.GetProperty("refreshTokenExpiresAt").GetDateTimeOffset();
            (expiresAt - loginAt).ShouldBeLessThan(TimeSpan.FromHours(12).Add(TimeSpan.FromMinutes(1)));

            factory.Clock.Advance(TimeSpan.FromMinutes(21));
            await (await factory.AdminRefreshAsync(token)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task InactiveAdmin_CannotRefresh()
    {
        var session = await factory.SignInAdminAsync(await factory.CreateAdminAsync(["OrdersManager"]));
        await using (var db = factory.CreateDbContext())
        {
            await db.AdminUsers.Where(a => a.Id == session.Account.Id).ExecuteUpdateAsync(s => s.SetProperty(a => a.IsActive, false), Ct);
        }

        await (await factory.AdminRefreshAsync(session.RefreshToken)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        await (await factory.Client(session.AccessToken).GetAsync("/api/v1/admin/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");
    }

    [Fact]
    public async Task Refresh_ReturnsCurrentPermissions_AfterARoleChange()
    {
        var session = await factory.SignInAdminAsync(await factory.CreateAdminAsync(["CatalogManager"]));
        var marketing = await factory.RoleIdAsync("MarketingManager");
        await using (var db = factory.CreateDbContext())
        {
            await db.AdminUserRoles.Where(r => r.AdminUserId == session.Account.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.RoleId, marketing), Ct);
        }

        var body = await (await factory.AdminRefreshAsync(session.RefreshToken)).JsonAsync();

        var permissions = IdentityTestHelpers.JwtPayload(body.GetProperty("accessToken").GetString()!).GetProperty("perm").EnumerateArray().Select(p => p.GetString()).ToList();
        permissions.ShouldContain("marketing.write");
        permissions.ShouldNotContain("catalog.write");
        body.GetProperty("admin").GetProperty("permissions").EnumerateArray().Select(p => p.GetString()).ShouldContain("marketing.publish");
    }

    [Fact]
    public async Task Logout_RevokesTheSession()
    {
        var session = await factory.SignInAdminAsync(await factory.CreateAdminAsync(["OrdersManager"]));

        (await factory.Client(session.AccessToken).PostAsync("/api/v1/admin/auth/logout", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await (await factory.AdminRefreshAsync(session.RefreshToken)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
    }

    [Fact]
    public async Task PendingPasswordChange_BlocksEverythingExceptMeAndPassword()
    {
        var account = await factory.CreateAdminAsync(["SuperAdmin"], mustChangePassword: true);
        var session = await factory.SignInAdminAsync(account);
        session.Body.GetProperty("admin").GetProperty("mustChangePassword").GetBoolean().ShouldBeTrue();
        var client = factory.Client(session.AccessToken);

        (await client.GetAsync("/api/v1/admin/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        foreach (var url in new[] { "/api/v1/admin/admin-users", "/api/v1/admin/roles", "/api/v1/admin/permissions", "/api/v1/admin/audit-logs" })
        {
            var problem = await (await client.GetAsync(url, Ct)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "admin.password_change_required");
            problem.GetProperty("title").GetString().ShouldBe("يجب تغيير كلمة المرور أولاً");
        }

        (await factory.AdminRefreshAsync(session.RefreshToken)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_Validates_ClearsTheFlag_RevokesOtherSessions_AndKeepsTheCurrentOne()
    {
        var account = await factory.CreateAdminAsync(["CatalogManager"], mustChangePassword: true);
        var other = await factory.SignInAdminAsync(account);
        var current = await factory.SignInAdminAsync(account);
        var client = factory.Client(current.AccessToken);

        await (await client.PutAsJsonAsync("/api/v1/admin/me/password", new { currentPassword = "Wrong-Password-123", newPassword = "Brand-New-Pass-2026" }, Ct))
            .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "admin.current_password_invalid");
        var shortPassword = await client.PutAsJsonAsync("/api/v1/admin/me/password", new { currentPassword = account.Password, newPassword = "Short-1234!" }, Ct);
        (await shortPassword.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors").TryGetProperty("newPassword", out _).ShouldBeTrue();

        var response = await client.PutAsJsonAsync("/api/v1/admin/me/password", new { currentPassword = account.Password, newPassword = "Brand-New-Pass-2026" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        await using (var db = factory.CreateDbContext())
        {
            (await db.AdminUsers.SingleAsync(a => a.Id == account.Id, Ct)).MustChangePassword.ShouldBeFalse();
        }

        await (await factory.AdminRefreshAsync(other.RefreshToken)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        var refreshed = await factory.AdminRefreshAsync(current.RefreshToken);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await refreshed.JsonAsync()).GetProperty("admin").GetProperty("mustChangePassword").GetBoolean().ShouldBeFalse();
        (await factory.AdminLoginAsync(account.Email, "Brand-New-Pass-2026")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await (await factory.AdminLoginAsync(account.Email, account.Password)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "admin.invalid_credentials");
    }
}
