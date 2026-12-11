using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 17: admin login, generic failures, lockout and per-IP rate limit.</summary>
[Collection(ApiCollection.Name)]
public class AdminAuthTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CorrectCredentials_ReturnTokensWithPermissions_AndProfile()
    {
        var account = await factory.CreateAdminAsync(["CatalogManager"]);

        var response = await factory.AdminLoginAsync(account.Email.ToUpperInvariant(), account.Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.JsonAsync();
        var payload = IdentityTestHelpers.JwtPayload(body.GetProperty("accessToken").GetString()!);
        IdentityTestHelpers.JwtHeader(body.GetProperty("accessToken").GetString()!).GetProperty("alg").GetString().ShouldBe("ES256");
        payload.GetProperty("aud").GetString().ShouldBe("zebda-admin");
        payload.GetProperty("iss").GetString().ShouldBe("zebda-api");
        payload.GetProperty("actor_kind").GetString().ShouldBe("admin");
        payload.GetProperty("sub").GetString().ShouldBe(account.Id.ToString());
        payload.GetProperty("perm").EnumerateArray().Select(p => p.GetString()).ShouldBe(
            ["catalog.read", "catalog.write", "catalog.pricing", "catalog.stock", "reports.read", "settings.read"], ignoreOrder: true);
        (payload.GetProperty("exp").GetInt64() - payload.GetProperty("iat").GetInt64()).ShouldBe(15 * 60);

        var admin = body.GetProperty("admin");
        admin.GetProperty("email").GetString().ShouldBe(account.Email);
        admin.GetProperty("mustChangePassword").GetBoolean().ShouldBeFalse();
        admin.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["CatalogManager"]);

        await using var db = factory.CreateDbContext();
        (await db.AdminUsers.SingleAsync(a => a.Id == account.Id, Ct)).LastLoginAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task WrongPassword_UnknownEmail_InactiveAdmin_AllReturnTheSame401()
    {
        var account = await factory.CreateAdminAsync(["CatalogManager"]);
        var inactive = await factory.CreateAdminAsync(["CatalogManager"]);
        await using (var db = factory.CreateDbContext())
        {
            await db.AdminUsers.Where(a => a.Id == inactive.Id).ExecuteUpdateAsync(s => s.SetProperty(a => a.IsActive, false), Ct);
        }

        var bodies = new List<string>();
        foreach (var (email, password) in new[] { (account.Email, "Wrong-Password-123"), ("nobody@zebda.test", "Wrong-Password-123"), (inactive.Email, inactive.Password) })
        {
            var response = await factory.AdminLoginAsync(email, password);
            var problem = await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "admin.invalid_credentials");
            problem.GetProperty("title").GetString().ShouldBe("البريد الإلكتروني أو كلمة المرور غير صحيحة");
            bodies.Add(problem.GetProperty("title").GetString() + problem.GetProperty("status").GetInt32());
        }

        bodies.Distinct().ShouldHaveSingleItem();
    }

    [Fact]
    public async Task FiveWrongPasswords_LockTheAccountFor15Minutes_ThenACorrectLoginResetsTheCounter()
    {
        var account = await factory.CreateAdminAsync(["CatalogManager"]);
        for (var i = 1; i <= 4; i++)
        {
            await (await factory.AdminLoginAsync(account.Email, "Wrong-Password-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "admin.invalid_credentials");
        }

        var fifth = await factory.AdminLoginAsync(account.Email, "Wrong-Password-123");
        var problem = await fifth.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "admin.locked_out");
        problem.GetProperty("title").GetString().ShouldBe("تم إيقاف تسجيل الدخول مؤقتاً بسبب محاولات خاطئة متكررة");
        fifth.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBeInRange(1, 900);

        var correctWhileLocked = await factory.AdminLoginAsync(account.Email, account.Password);
        await correctWhileLocked.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "admin.locked_out");

        using (factory.Clock.Travel(TimeSpan.FromMinutes(10)))
        {
            await (await factory.AdminLoginAsync(account.Email, account.Password)).ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "admin.locked_out");
        }

        using (factory.Clock.Travel(TimeSpan.FromMinutes(15).Add(TimeSpan.FromSeconds(1))))
        {
            (await factory.AdminLoginAsync(account.Email, account.Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await using var db = factory.CreateDbContext();
        var admin = await db.AdminUsers.SingleAsync(a => a.Id == account.Id, Ct);
        admin.FailedLoginCount.ShouldBe(0);
        admin.LockoutUntil.ShouldBeNull();
    }

    [Fact]
    public async Task InvalidBody_Returns400()
    {
        var response = await factory.Client().PostAsJsonAsync("/api/v1/admin/auth/login", new { email = "not-an-email", password = "" }, Ct);

        var errors = (await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors");
        errors.TryGetProperty("password", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task EleventhLoginFromOneIp_Within15Minutes_Returns429RateLimited()
    {
        await using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:Policies:admin-login:PermitLimit", "10"));
        var client = limited.CreateClient();
        client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, "10.20.30.40");

        for (var i = 0; i < 10; i++)
        {
            (await client.PostAsJsonAsync("/api/v1/admin/auth/login", new { email = "nobody@zebda.test", password = "Wrong-Password-123" }, Ct))
                .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var eleventh = await client.PostAsJsonAsync("/api/v1/admin/auth/login", new { email = "nobody@zebda.test", password = "Wrong-Password-123" }, Ct);
        await eleventh.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");

        var otherIp = limited.CreateClient();
        otherIp.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, "10.20.30.41");
        (await otherIp.PostAsJsonAsync("/api/v1/admin/auth/login", new { email = "nobody@zebda.test", password = "Wrong-Password-123" }, Ct))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
