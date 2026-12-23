using System.Net;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>P0 AC 19 + P1 AC 28–29: RTL Arabic host, cookie login, redirects and the password-change gate.</summary>
public class AdminHostTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Unauthenticated_ProtectedPage_RedirectsToLoginWithReturnUrl()
    {
        await using var factory = new AdminAppFactory();

        var response = await factory.Browser().GetAsync("/admin-users", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldEndWith("/login?returnUrl=%2Fadmin-users");
    }

    [Fact]
    public async Task LoginPage_IsArabicRtl()
    {
        await using var factory = new AdminAppFactory();

        var html = await factory.Browser().GetHtmlAsync("/login");

        html.ShouldContain("<html lang=\"ar\" dir=\"rtl\">");
        html.ShouldContain("mud-application-layout-rtl");
        html.ShouldContain("تسجيل الدخول");
        html.ShouldContain("البريد الإلكتروني");
        html.ShouldContain("كلمة المرور");
    }

    [Theory]
    [InlineData("/admin-users", "/admin-users")]
    [InlineData("https://evil.example/steal", "/")]
    [InlineData("//evil.example", "/")]
    [InlineData("/\\evil.example", "/")]
    public async Task SuccessfulLogin_SetsTheCookie_AndRedirectsOnlyToLocalUrls(string returnUrl, string expected)
    {
        await using var factory = new AdminAppFactory();
        factory.Api.AdminLoginAsync(Arg.Any<AdminLoginRequest>(), Arg.Any<CancellationToken>()).Returns(FakeApi.Auth(false, "admins.manage"));
        var client = factory.Browser();

        var response = await AdminAppFactory.LoginAsync(client, returnUrl);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.LocalRedirect().ShouldBe(expected);
        response.Headers.GetValues("Set-Cookie").ShouldContain(c => c.StartsWith("zebda-admin=", StringComparison.Ordinal) && c.Contains("httponly") && c.Contains("samesite=strict"));
        await factory.Api.Received(1).AdminLoginAsync(Arg.Is<AdminLoginRequest>(r => r.Email == "owner@zebda.test" && r.Password == "Correct-Password-1"), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(401, "admin.invalid_credentials", "البريد الإلكتروني أو كلمة المرور غير صحيحة")]
    [InlineData(429, "admin.locked_out", "تم إيقاف تسجيل الدخول مؤقتاً بسبب محاولات خاطئة متكررة")]
    [InlineData(429, "common.rate_limited", "عدد الطلبات كبير جداً، حاول مرة أخرى بعد قليل")]
    public async Task FailedLogin_ShowsTheProblemTitle(int status, string code, string title)
    {
        await using var factory = new AdminAppFactory();
        factory.Api.AdminLoginAsync(Arg.Any<AdminLoginRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(FakeApi.Problem(status, code, title));
        var client = factory.Browser();

        var response = await AdminAppFactory.LoginAsync(client);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var html = await response.HtmlAsync();
        html.ShouldContain(title);
        response.Headers.TryGetValues("Set-Cookie", out var cookies).ShouldBe(cookies?.Any(c => c.StartsWith("zebda-admin=", StringComparison.Ordinal)) == true);
        (cookies ?? []).ShouldNotContain(c => c.StartsWith("zebda-admin=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EmptyLoginForm_ShowsArabicValidation_WithoutCallingTheApi()
    {
        await using var factory = new AdminAppFactory();

        var response = await AdminAppFactory.PostFormAsync(factory.Browser(), "/login", "login", new Dictionary<string, string> { ["Input.Email"] = "", ["Input.Password"] = "" });

        var html = await response.HtmlAsync();
        html.ShouldContain("البريد الإلكتروني مطلوب");
        html.ShouldContain("كلمة المرور مطلوبة");
        await factory.Api.DidNotReceive().AdminLoginAsync(Arg.Any<AdminLoginRequest>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SignedIn_HomeShowsNameStatusAndPermittedNavigation()
    {
        await using var factory = new AdminAppFactory();
        var client = await factory.SignedInAsync(false, "audit.read");

        var html = await client.GetHtmlAsync("/");

        html.ShouldContain("<html lang=\"ar\" dir=\"rtl\">");
        html.ShouldContain("mud-application-layout-rtl");
        html.ShouldContain("مدير التجربة");
        html.ShouldContain("الخادم يعمل");
        html.ShouldContain("سجل العمليات");
        html.ShouldNotContain("المستخدمون والصلاحيات");
        html.ShouldContain("تسجيل الخروج");
    }

    [Fact]
    public async Task Home_ShowsServerDown_WhenApiFails()
    {
        await using var factory = new AdminAppFactory(FakeApi.Down());
        var client = await factory.SignedInAsync();

        var html = await client.GetHtmlAsync("/");

        html.ShouldContain("تعذّر الاتصال بالخادم");
    }

    [Fact]
    public async Task MissingPermission_RedirectsToAccessDenied()
    {
        await using var factory = new AdminAppFactory();
        var client = await factory.SignedInAsync(false, "audit.read");

        var response = await client.GetAsync("/admin-users", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldContain("/access-denied");
        (await client.GetHtmlAsync("/access-denied")).ShouldContain("ليس لديك صلاحية لعرض هذه الصفحة");
    }

    [Fact]
    public async Task PendingPasswordChange_SendsEveryPageToChangePassword()
    {
        await using var factory = new AdminAppFactory();
        factory.Api.AdminLoginAsync(Arg.Any<AdminLoginRequest>(), Arg.Any<CancellationToken>()).Returns(FakeApi.Auth(true, "admins.manage"));
        var client = factory.Browser();

        var login = await AdminAppFactory.LoginAsync(client, "/admin-users");
        login.LocalRedirect().ShouldBe("/change-password?returnUrl=%2Fadmin-users");

        var home = await client.GetAsync("/", Ct);
        home.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        home.Headers.Location!.ToString().ShouldEndWith("/change-password");
        (await client.GetHtmlAsync("/change-password")).ShouldContain("يجب تغيير كلمة المرور المؤقتة قبل المتابعة");
    }

    [Fact]
    public async Task ChangePassword_ReissuesTheCookie_AndUnlocksThePages()
    {
        await using var factory = new AdminAppFactory();
        var client = await factory.SignedInAsync(true, "admins.manage");

        var response = await AdminAppFactory.PostFormAsync(
            client,
            "/change-password?returnUrl=%2F",
            "change-password",
            new Dictionary<string, string>
            {
                ["Input.CurrentPassword"] = "Temp-Password-1",
                ["Input.NewPassword"] = "Brand-New-Pass-2026",
                ["Input.ConfirmPassword"] = "Brand-New-Pass-2026",
            });

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.LocalRedirect().ShouldBe("/");
        await factory.Api.Received(1).ChangeAdminPasswordAsync(Arg.Is<ChangePasswordRequest>(r => r.NewPassword == "Brand-New-Pass-2026"), Arg.Any<CancellationToken>());
        var home = await client.GetAsync("/", Ct);
        home.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ChangePassword_ShowsValidationAndApiErrors()
    {
        await using var factory = new AdminAppFactory();
        var client = await factory.SignedInAsync(true);
        factory.Api.ChangeAdminPasswordAsync(Arg.Any<ChangePasswordRequest>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(422, "admin.current_password_invalid", "كلمة المرور الحالية غير صحيحة"));

        var mismatch = await AdminAppFactory.PostFormAsync(client, "/change-password", "change-password", new Dictionary<string, string>
        {
            ["Input.CurrentPassword"] = "x",
            ["Input.NewPassword"] = "Brand-New-Pass-2026",
            ["Input.ConfirmPassword"] = "Other-Pass-2026!",
        });
        (await mismatch.HtmlAsync()).ShouldContain("كلمتا المرور غير متطابقتين");

        var wrongCurrent = await AdminAppFactory.PostFormAsync(client, "/change-password", "change-password", new Dictionary<string, string>
        {
            ["Input.CurrentPassword"] = "Wrong-Password-1",
            ["Input.NewPassword"] = "Brand-New-Pass-2026",
            ["Input.ConfirmPassword"] = "Brand-New-Pass-2026",
        });
        (await wrongCurrent.HtmlAsync()).ShouldContain("كلمة المرور الحالية غير صحيحة");
    }

    [Fact]
    public async Task Logout_RevokesTheApiSession_AndClearsTheCookie()
    {
        await using var factory = new AdminAppFactory();
        var client = await factory.SignedInAsync();
        var home = await client.GetStringAsync("/", Ct);
        var token = System.Text.RegularExpressions.Regex.Match(home, "name=\"__RequestVerificationToken\" value=\"([^\"]+)\"").Groups[1].Value;

        var response = await client.PostAsync("/logout", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.LocalRedirect().ShouldBe("/login");
        await factory.Api.Received(1).AdminLogoutAsync(Arg.Any<CancellationToken>());
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    public static TheoryData<string> NoAnswers => ["refused", "timeout", "broken off"];

    private static Exception NoAnswer(string kind) => kind switch
    {
        "refused" => new HttpRequestException("connection refused"),
        "timeout" => new TaskCanceledException("HttpClient.Timeout", new TimeoutException()),
        _ => new IOException("connection reset"),
    };

    /// <summary>P5 A5: every "no answer" shows the connection text, not the error page.</summary>
    [Theory]
    [MemberData(nameof(NoAnswers))]
    public async Task LoginAndChangePassword_WithoutAnAnswer_ShowTheConnectionError(string kind)
    {
        await using var factory = new AdminAppFactory();
        var client = await factory.SignedInAsync(true);
        factory.Api.AdminLoginAsync(Arg.Any<AdminLoginRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(NoAnswer(kind));
        factory.Api.ChangeAdminPasswordAsync(Arg.Any<ChangePasswordRequest>(), Arg.Any<CancellationToken>()).ThrowsAsync(NoAnswer(kind));

        var login = await AdminAppFactory.LoginAsync(factory.Browser());
        var change = await AdminAppFactory.PostFormAsync(client, "/change-password", "change-password", new Dictionary<string, string>
        {
            ["Input.CurrentPassword"] = "Temp-Password-1",
            ["Input.NewPassword"] = "Brand-New-Pass-2026",
            ["Input.ConfirmPassword"] = "Brand-New-Pass-2026",
        });

        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await login.HtmlAsync()).ShouldContain(Zebda.Admin.Components.Shared.ApiCaller.ConnectionError);
        change.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await change.HtmlAsync()).ShouldContain(Zebda.Admin.Components.Shared.ApiCaller.ConnectionError);
    }

    /// <summary>P5 A5: a timeout must not leave the admin signed in.</summary>
    [Theory]
    [MemberData(nameof(NoAnswers))]
    public async Task Logout_WithoutAnAnswer_EndsTheLocalSession(string kind)
    {
        await using var factory = new AdminAppFactory();
        var client = await factory.SignedInAsync();
        factory.Api.AdminLogoutAsync(Arg.Any<CancellationToken>()).ThrowsAsync(NoAnswer(kind));
        var home = await client.GetStringAsync("/", Ct);
        var token = System.Text.RegularExpressions.Regex.Match(home, "name=\"__RequestVerificationToken\" value=\"([^\"]+)\"").Groups[1].Value;
        var sessions = (System.Collections.IDictionary)typeof(Zebda.Admin.Auth.InMemoryAdminSessionStore)
            .GetField("_sessions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .GetValue(factory.Services.GetService(typeof(Zebda.Admin.Auth.IAdminSessionStore)))!;
        sessions.Count.ShouldBe(1);

        var response = await client.PostAsync("/logout", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.LocalRedirect().ShouldBe("/login");
        sessions.Count.ShouldBe(0);
        (await client.GetAsync("/", Ct)).StatusCode.ShouldBe(HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Logout_WithoutAntiforgeryToken_IsRejected()
    {
        await using var factory = new AdminAppFactory();
        var client = await factory.SignedInAsync();

        var response = await client.PostAsync("/logout", new FormUrlEncodedContent(new Dictionary<string, string>()), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await factory.Api.DidNotReceive().AdminLogoutAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CookieWhoseServerSessionIsGone_IsRejected()
    {
        await using var factory = new AdminAppFactory();
        var client = await factory.SignedInAsync();
        // Emptying the server-side store is what an Admin restart does (D-032).
        var store = factory.Services.GetService(typeof(Zebda.Admin.Auth.IAdminSessionStore)) as Zebda.Admin.Auth.InMemoryAdminSessionStore;
        store.ShouldNotBeNull();
        var field = typeof(Zebda.Admin.Auth.InMemoryAdminSessionStore).GetField("_sessions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        ((System.Collections.IDictionary)field.GetValue(store)!).Clear();

        var response = await client.GetAsync("/", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        response.Headers.Location!.ToString().ShouldContain("/login");
    }

    [Fact]
    public async Task UnknownPage_ShowsArabicNotFound()
    {
        await using var factory = new AdminAppFactory();

        var response = await factory.Browser().GetAsync("/missing-page", Ct);

        (await response.HtmlAsync()).ShouldContain("الصفحة غير موجودة");
    }
}
