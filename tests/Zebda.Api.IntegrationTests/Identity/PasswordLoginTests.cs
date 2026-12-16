using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AUTH (D-055) AC 3, 5–10: <c>POST /auth/password/login</c>.</summary>
[Collection(ApiCollection.Name)]
public class PasswordLoginTests(ZebdaApiFactory factory)
{
    private const string Password = "Correct-Pass-1";
    private const string InvalidTitle = "رقم الموبايل أو كلمة المرور غير صحيحة";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Customer> LoadAsync(Guid id)
    {
        await using var db = factory.CreateDbContext();
        return await db.Customers.AsNoTracking().Include(c => c.Devices).SingleAsync(c => c.Id == id, Ct);
    }

    private async Task<int> FamiliesAsync(Guid customerId)
    {
        await using var db = factory.CreateDbContext();
        return await db.RefreshTokens.Where(t => t.CustomerId == customerId).Select(t => t.FamilyId).Distinct().CountAsync(Ct);
    }

    private static async Task ShouldBeInvalidCredentialsAsync(HttpResponseMessage response)
    {
        var body = await response.ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.invalid_credentials");
        body.GetProperty("title").GetString().ShouldBe(InvalidTitle);
        body.TryGetProperty("errors", out _).ShouldBeFalse();
    }

    [Theory]
    [InlineData("local")]
    [InlineData("e164")]
    [InlineData("international")]
    [InlineData("arabic")]
    public async Task CorrectPassword_InAnyPhoneFormat_SignsIn_LikeVerify(string format)
    {
        var session = await factory.SignInCustomerWithPasswordAsync(Password);
        var phone = format switch
        {
            "e164" => "+2" + session.Phone,
            "international" => "002" + session.Phone,
            "arabic" => string.Concat(session.Phone.Select(c => (char)('٠' + (c - '0')))),
            _ => session.Phone,
        };
        var familiesBefore = await FamiliesAsync(session.CustomerId);

        var response = await factory.PasswordLoginAsync(phone, Password, "device-pwd", "iOS");

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var body = await response.JsonAsync();
        var customer = body.GetProperty("customer");
        customer.GetProperty("id").GetGuid().ShouldBe(session.CustomerId);
        customer.GetProperty("isNew").GetBoolean().ShouldBeFalse();
        customer.GetProperty("passwordSet").GetBoolean().ShouldBeTrue();
        customer.GetProperty("profileComplete").GetBoolean().ShouldBeFalse();
        body.GetProperty("accessTokenExpiresAt").GetString()!.ShouldEndWith("Z");
        body.GetProperty("refreshTokenExpiresAt").GetString()!.ShouldEndWith("Z");

        var stored = await LoadAsync(session.CustomerId);
        stored.FailedLoginCount.ShouldBe(0);
        stored.LockoutUntil.ShouldBeNull();
        stored.Devices.ShouldContain(d => d.DeviceIdHash.SequenceEqual(IdentityTestHelpers.Sha256("device-pwd")) && d.Platform == DevicePlatform.Ios);
        (await FamiliesAsync(session.CustomerId)).ShouldBe(familiesBefore + 1);

        // The new refresh token works and the refreshed customer still has a password.
        var refreshed = await factory.RefreshCustomerAsync(body.GetProperty("refreshToken").GetString()!, "device-pwd");
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await refreshed.JsonAsync()).GetProperty("customer").GetProperty("passwordSet").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task PasswordToken_CarriesPwdAmrAndAuthTime_AndTheUsualClaims()
    {
        var session = await factory.SignInCustomerWithPasswordAsync(Password);

        var signedIn = await factory.PasswordSignInAsync(session.Phone, Password);

        var payload = IdentityTestHelpers.JwtPayload(signedIn.AccessToken);
        payload.GetProperty("amr").EnumerateArray().Select(a => a.GetString()).ShouldBe(["pwd"]);
        payload.GetProperty("auth_time").GetInt64().ShouldBe(payload.GetProperty("iat").GetInt64());
        payload.GetProperty("sub").GetString().ShouldBe(session.CustomerId.ToString());
        payload.GetProperty("aud").GetString().ShouldBe("zebda-customer");
        payload.GetProperty("actor_kind").GetString().ShouldBe("customer");
        Guid.TryParse(payload.GetProperty("sid").GetString(), out _).ShouldBeTrue();
        (await factory.Client(signedIn.AccessToken).GetAsync("/api/v1/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task WrongPassword_UnknownPhone_AndNoPassword_AllGiveTheSame401()
    {
        var withPassword = await factory.SignInCustomerWithPasswordAsync(Password);
        var withoutPassword = await factory.SignInCustomerAsync();

        await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(withPassword.Phone, "Wrong-Pass-1"));
        await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(IdentityTestHelpers.RandomLocalPhone(), Password));
        await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(withoutPassword.Phone, Password));

        (await LoadAsync(withPassword.CustomerId)).FailedLoginCount.ShouldBe(1);
        (await LoadAsync(withoutPassword.CustomerId)).FailedLoginCount.ShouldBe(0);
        (await FamiliesAsync(withoutPassword.CustomerId)).ShouldBe(1);
    }

    [Fact]
    public async Task FifthWrongPassword_LocksOut_ThenEverythingIs429_UntilTheLockoutEnds()
    {
        var session = await factory.SignInCustomerWithPasswordAsync(Password);
        using var travel = factory.Clock.Travel(TimeSpan.Zero);
        for (var i = 1; i <= 4; i++)
        {
            await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(session.Phone, "Wrong-Pass-1"));
            (await LoadAsync(session.CustomerId)).FailedLoginCount.ShouldBe(i);
        }

        var fifth = await factory.PasswordLoginAsync(session.Phone, "Wrong-Pass-1");

        var body = await fifth.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "auth.locked_out");
        body.GetProperty("title").GetString().ShouldBe("تم إيقاف الدخول بكلمة المرور مؤقتاً بسبب محاولات خاطئة متكررة، حاول بعد قليل أو استخدم «نسيت كلمة المرور»");
        fifth.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBeInRange(895, 900);
        var locked = await LoadAsync(session.CustomerId);
        locked.FailedLoginCount.ShouldBe(0);
        locked.LockoutUntil!.Value.ShouldBeInRange(factory.Clock.GetUtcNow().AddMinutes(15).AddSeconds(-5), factory.Clock.GetUtcNow().AddMinutes(15));

        // During the lockout neither a correct nor a wrong password is checked or counted.
        factory.Clock.Advance(TimeSpan.FromMinutes(10));
        var correct = await factory.PasswordLoginAsync(session.Phone, Password);
        await correct.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "auth.locked_out");
        correct.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBeInRange(295, 300);
        await (await factory.PasswordLoginAsync(session.Phone, "Wrong-Pass-1")).ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "auth.locked_out");
        (await LoadAsync(session.CustomerId)).FailedLoginCount.ShouldBe(0);

        // After the lockout the correct password works again.
        factory.Clock.Advance(TimeSpan.FromMinutes(5).Add(TimeSpan.FromSeconds(1)));
        (await factory.PasswordLoginAsync(session.Phone, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await LoadAsync(session.CustomerId)).LockoutUntil.ShouldBeNull();
    }

    [Fact]
    public async Task ASuccessInBetween_ResetsTheCount()
    {
        var session = await factory.SignInCustomerWithPasswordAsync(Password);
        for (var i = 0; i < 4; i++)
        {
            await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(session.Phone, "Wrong-Pass-1"));
        }

        (await factory.PasswordLoginAsync(session.Phone, Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await LoadAsync(session.CustomerId)).FailedLoginCount.ShouldBe(0);

        for (var i = 0; i < 4; i++)
        {
            await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(session.Phone, "Wrong-Pass-1"));
        }

        (await LoadAsync(session.CustomerId)).FailedLoginCount.ShouldBe(4);
    }

    [Fact]
    public async Task TenParallelWrongPasswords_StartExactlyOneLockout_AndLoseNoFailure()
    {
        var session = await factory.SignInCustomerWithPasswordAsync(Password);
        var client = factory.Client();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => client.PostAsJsonAsync(
            "/api/v1/auth/password/login", new { phone = session.Phone, password = "Wrong-Pass-1", deviceId = "device-par", platform = "Android" }, Ct)));

        responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized).ShouldBe(4);
        responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests).ShouldBe(6);
        var stored = await LoadAsync(session.CustomerId);
        stored.FailedLoginCount.ShouldBe(0);
        stored.LockoutUntil.ShouldNotBeNull();

        // Exactly 5 failures were counted (4 x 401 + the one that started the lockout); the other 5 hit the lockout and were not
        // counted. Every 429 reports (almost) the full 15 minutes, so only one lockout was started.
        responses.Where(r => r.StatusCode == HttpStatusCode.TooManyRequests)
            .ShouldAllBe(r => r.Headers.RetryAfter!.Delta!.Value.TotalSeconds >= 880);
        (await factory.PasswordLoginAsync(session.Phone, Password)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Blocked_CorrectPassword_Is403_WithoutASession_WrongPasswordIsCounted401()
    {
        var session = await factory.SignInCustomerWithPasswordAsync(Password);
        await factory.SetCustomerStatusAsync(session.CustomerId, CustomerStatus.Blocked);
        var families = await FamiliesAsync(session.CustomerId);

        await (await factory.PasswordLoginAsync(session.Phone, Password)).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
        (await FamiliesAsync(session.CustomerId)).ShouldBe(families);
        (await LoadAsync(session.CustomerId)).FailedLoginCount.ShouldBe(0);

        await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(session.Phone, "Wrong-Pass-1"));
        (await LoadAsync(session.CustomerId)).FailedLoginCount.ShouldBe(1);
    }

    [Fact]
    public async Task PendingDeletion_CorrectPassword_Reactivates()
    {
        var session = await factory.SignInCustomerWithPasswordAsync(Password);
        await factory.SetCustomerStatusAsync(session.CustomerId, CustomerStatus.PendingDeletion, factory.Clock.GetUtcNow());

        var response = await factory.PasswordLoginAsync(session.Phone, Password);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.JsonAsync()).GetProperty("customer").GetProperty("isNew").GetBoolean().ShouldBeFalse();
        var stored = await LoadAsync(session.CustomerId);
        stored.Status.ShouldBe(CustomerStatus.Active);
        stored.DeletionRequestedAt.ShouldBeNull();
    }

    [Fact]
    public async Task ArabicDigits_MatchAsciiDigits_BothWays_AndSpacesAreSignificant()
    {
        var arabicFirst = await factory.SignInCustomerWithPasswordAsync("pass٢٠٢٦word");
        (await factory.PasswordLoginAsync(arabicFirst.Phone, "pass2026word")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.PasswordLoginAsync(arabicFirst.Phone, "pass۲۰۲۶word")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var asciiFirst = await factory.SignInCustomerWithPasswordAsync("pass2026word");
        (await factory.PasswordLoginAsync(asciiFirst.Phone, "pass٢٠٢٦word")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(asciiFirst.Phone, " pass2026word"));
        await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(asciiFirst.Phone, "pass2026word "));
    }

    [Fact]
    public async Task Validation_Returns400_ForEachField()
    {
        var tooLong = await factory.PasswordLoginAsync(IdentityTestHelpers.RandomLocalPhone(), new string('p', 129));
        var body = await tooLong.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        body.GetProperty("errors").GetProperty("password")[0].GetString().ShouldBe("كلمة المرور طويلة جداً");

        var empty = await factory.Client().PostAsJsonAsync("/api/v1/auth/password/login", new { phone = "0130", password = "", deviceId = "", platform = "Android" }, Ct);
        var errors = (await empty.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed")).GetProperty("errors");
        errors.GetProperty("phone")[0].GetString().ShouldBe(PhoneNumber.InvalidMessage);
        errors.GetProperty("password")[0].GetString().ShouldBe("كلمة المرور مطلوبة");
        errors.GetProperty("deviceId")[0].GetString().ShouldBe("معرّف الجهاز مطلوب");

        // 128 characters are accepted by validation (then simply wrong).
        await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(IdentityTestHelpers.RandomLocalPhone(), new string('p', 128)));
    }

    [Fact]
    public async Task TwentyFirstRequestFromOneIp_Returns429CommonRateLimited()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:Policies:password-login:PermitLimit", "20"));
        var client = limited.CreateClient();
        client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, "198.51.100.41");

        for (var i = 0; i < 20; i++)
        {
            var response = await client.PostAsJsonAsync(
                "/api/v1/auth/password/login", new { phone = IdentityTestHelpers.RandomLocalPhone(), password = "x", deviceId = "d", platform = "Android" }, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var rejected = await client.PostAsJsonAsync(
            "/api/v1/auth/password/login", new { phone = IdentityTestHelpers.RandomLocalPhone(), password = "x", deviceId = "d", platform = "Android" }, Ct);

        await rejected.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");
    }

    [Fact]
    public async Task NoPasswordOrPhoneIsLogged()
    {
        var session = await factory.SignInCustomerWithPasswordAsync("Secret-Log-Pass-9");
        var marker = factory.Logs.Events.Count;

        await factory.PasswordLoginAsync(session.Phone, "Secret-Log-Pass-9");
        for (var i = 0; i < 5; i++)
        {
            await factory.PasswordLoginAsync(session.Phone, "Wrong-Log-Pass-9");
        }

        var events = factory.Logs.Events.Skip(marker).ToList();

        // Positive guard: the lockout warning (written before the response) was captured, so the negative checks below are real.
        events.ShouldContain(e => e.RenderMessage().Contains("locked out after repeated wrong passwords", StringComparison.Ordinal)
            && e.RenderMessage().Contains(session.CustomerId.ToString(), StringComparison.Ordinal));
        var digits = session.Phone.Substring(1);
        foreach (var logEvent in events)
        {
            var text = logEvent.RenderMessage() + " " + string.Join(" ", logEvent.Properties.Select(p => $"{p.Key}={p.Value}"));
            text.ShouldNotContain("Log-Pass-9");
            text.ShouldNotContain(digits);
        }
    }

    [Fact]
    public async Task WhitespaceOnlyPassword_CanBeSet_AndUsedToSignIn()
    {
        // Rework R1 finding 2: newPassword has no whitespace rule, so login must accept a whitespace-only password too.
        var session = await factory.SignInCustomerWithPasswordAsync("        ");

        (await factory.PasswordLoginAsync(session.Phone, "        ")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await ShouldBeInvalidCredentialsAsync(await factory.PasswordLoginAsync(session.Phone, "       "));
    }
}
