using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AUTH (D-055) AC 11–16: <c>PUT /me/password</c> and <c>passwordSet</c> in responses.</summary>
[Collection(ApiCollection.Name)]
public class SetPasswordTests(ZebdaApiFactory factory)
{
    private const string Password = "First-Pass-1";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Customer> LoadAsync(Guid id)
    {
        await using var db = factory.CreateDbContext();
        return await db.Customers.AsNoTracking().SingleAsync(c => c.Id == id, Ct);
    }

    /// <summary>A second OTP sign-in for the same phone (after the resend spacing).</summary>
    private async Task<CustomerSession> OtpAgainAsync(string phone)
    {
        factory.Clock.Advance(TimeSpan.FromSeconds(61));
        return await factory.SignInCustomerAsync(phone);
    }

    [Fact]
    public async Task FirstPassword_FromARefreshedToken_IsStored_AndRevokesOtherFamiliesOnly()
    {
        using var travel = factory.Clock.Travel(TimeSpan.Zero);
        var deviceA = await factory.SignInCustomerAsync();
        var deviceB = await OtpAgainAsync(deviceA.Phone);
        var refreshed = await factory.RefreshCustomerAsync(deviceA.RefreshToken, deviceA.DeviceId);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var refreshedBody = await refreshed.JsonAsync();
        var accessA = refreshedBody.GetProperty("accessToken").GetString()!;
        var refreshA = refreshedBody.GetProperty("refreshToken").GetString()!;

        // New customer, incomplete profile (AC 15): allowed.
        var response = await factory.SetPasswordAsync(accessA, "12345678");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var stored = await LoadAsync(deviceA.CustomerId);
        stored.PasswordHash.ShouldNotBeNull();
        stored.PasswordHash.ShouldNotContain("12345678");
        Convert.FromBase64String(stored.PasswordHash)[0].ShouldBe((byte)0x01); // ASP.NET Core Identity v3 format marker.
        stored.PasswordSetAt.ShouldNotBeNull();
        stored.PasswordSetAt!.Value.ShouldBeInRange(factory.Clock.GetUtcNow().AddSeconds(-10), factory.Clock.GetUtcNow());

        await (await factory.RefreshCustomerAsync(deviceB.RefreshToken, deviceB.DeviceId)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.refresh_invalid");
        (await factory.RefreshCustomerAsync(refreshA, deviceA.DeviceId)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.PasswordLoginAsync(deviceA.Phone, "12345678")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reset_WithinTheOtpWindow_NeedsNoCurrentPassword()
    {
        using var travel = factory.Clock.Travel(TimeSpan.Zero);
        var first = await factory.SignInCustomerWithPasswordAsync(Password);
        await factory.PasswordLoginAsync(first.Phone, "Wrong-Pass-1");
        (await LoadAsync(first.CustomerId)).FailedLoginCount.ShouldBe(1);
        var otp = await OtpAgainAsync(first.Phone);
        factory.Clock.Advance(TimeSpan.FromMinutes(9).Add(TimeSpan.FromSeconds(55)));

        // Just inside the 10-minute window (the exact boundary is unit-tested); a sent currentPassword is ignored.
        var response = await factory.SetPasswordAsync(otp.AccessToken, "Reset-Pass-2", "ignored-wrong-current");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var stored = await LoadAsync(first.CustomerId);
        stored.FailedLoginCount.ShouldBe(0);
        stored.LockoutUntil.ShouldBeNull();
        await (await factory.PasswordLoginAsync(first.Phone, Password)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "auth.invalid_credentials");
        (await factory.PasswordLoginAsync(first.Phone, "Reset-Pass-2")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Reset_ClearsAnActiveLockout()
    {
        using var travel = factory.Clock.Travel(TimeSpan.Zero);
        var first = await factory.SignInCustomerWithPasswordAsync(Password);
        for (var i = 0; i < 5; i++)
        {
            await factory.PasswordLoginAsync(first.Phone, "Wrong-Pass-1");
        }

        (await LoadAsync(first.CustomerId)).LockoutUntil.ShouldNotBeNull();
        var otp = await OtpAgainAsync(first.Phone);

        (await factory.SetPasswordAsync(otp.AccessToken, "Reset-Pass-3")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var stored = await LoadAsync(first.CustomerId);
        stored.LockoutUntil.ShouldBeNull();
        stored.FailedLoginCount.ShouldBe(0);
        (await factory.PasswordLoginAsync(first.Phone, "Reset-Pass-3")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    public static TheoryData<string> NonFreshSources => new() { "password", "refresh", "stale-otp" };

    [Theory]
    [MemberData(nameof(NonFreshSources))]
    public async Task Change_FromANonFreshSession_RequiresTheCurrentPassword(string source)
    {
        using var travel = factory.Clock.Travel(TimeSpan.Zero);
        var first = await factory.SignInCustomerWithPasswordAsync(Password);
        string accessToken;
        switch (source)
        {
            case "password":
                accessToken = (await factory.PasswordSignInAsync(first.Phone, Password)).AccessToken;
                break;
            case "refresh":
                var refreshed = await factory.RefreshCustomerAsync(first.RefreshToken, first.DeviceId);
                accessToken = (await refreshed.JsonAsync()).GetProperty("accessToken").GetString()!;
                break;
            default:
                accessToken = (await OtpAgainAsync(first.Phone)).AccessToken;
                factory.Clock.Advance(TimeSpan.FromMinutes(10).Add(TimeSpan.FromSeconds(1)));
                break;
        }

        var missing = await factory.SetPasswordAsync(accessToken, "Next-Pass-1");
        var body = await missing.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.current_password_required");
        body.GetProperty("title").GetString().ShouldBe("أدخل كلمة المرور الحالية، أو سجّل الدخول برمز التحقق مرة أخرى");
        await (await factory.SetPasswordAsync(accessToken, "Next-Pass-1", string.Empty)).ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.current_password_required");
        (await LoadAsync(first.CustomerId)).FailedLoginCount.ShouldBe(0);

        var wrong = await factory.SetPasswordAsync(accessToken, "Next-Pass-1", "Wrong-Pass-1");
        (await wrong.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.current_password_invalid"))
            .GetProperty("title").GetString().ShouldBe("كلمة المرور الحالية غير صحيحة");
        (await LoadAsync(first.CustomerId)).FailedLoginCount.ShouldBe(1);

        (await factory.SetPasswordAsync(accessToken, "Next-Pass-1", Password)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await factory.PasswordLoginAsync(first.Phone, "Next-Pass-1")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task WrongCurrentPassword_FifthTime_LocksOut_AndThePasswordSignInIsLockedToo()
    {
        var first = await factory.SignInCustomerWithPasswordAsync(Password);
        var session = await factory.PasswordSignInAsync(first.Phone, Password);
        for (var i = 0; i < 4; i++)
        {
            await (await factory.SetPasswordAsync(session.AccessToken, "Next-Pass-1", "Wrong-Pass-1"))
                .ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.current_password_invalid");
        }

        var fifth = await factory.SetPasswordAsync(session.AccessToken, "Next-Pass-1", "Wrong-Pass-1");

        await fifth.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "auth.locked_out");
        fifth.Headers.RetryAfter!.Delta!.Value.TotalSeconds.ShouldBeInRange(890, 900);
        await (await factory.SetPasswordAsync(session.AccessToken, "Next-Pass-1", Password)).ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "auth.locked_out");
        await (await factory.PasswordLoginAsync(first.Phone, Password)).ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "auth.locked_out");
    }

    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public async Task NewPasswordLength_IsValidated(int length, bool accepted)
    {
        var session = await factory.SignInCustomerAsync();

        var response = await factory.SetPasswordAsync(session.AccessToken, new string('٥', length));

        if (accepted)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            return;
        }

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        body.GetProperty("errors").GetProperty("newPassword")[0].GetString().ShouldBe("كلمة المرور يجب أن تكون من 8 إلى 128 حرفاً");
        (await LoadAsync(session.CustomerId)).PasswordHash.ShouldBeNull();
    }

    [Fact]
    public async Task CurrentPasswordLongerThan128_Returns400()
    {
        var session = await factory.SignInCustomerAsync();

        var response = await factory.SetPasswordAsync(session.AccessToken, "12345678", new string('x', 129));

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        body.GetProperty("errors").GetProperty("currentPassword")[0].GetString().ShouldBe("كلمة المرور طويلة جداً");
    }

    [Fact]
    public async Task Anonymous_Is401_Blocked_Is403()
    {
        await (await factory.Client().PutAsJsonAsync("/api/v1/me/password", new { newPassword = "12345678" }, Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "common.unauthorized");

        var session = await factory.SignInCustomerAsync();
        await factory.SetCustomerStatusAsync(session.CustomerId, CustomerStatus.Blocked);
        await (await factory.SetPasswordAsync(session.AccessToken, "12345678")).ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
    }

    [Fact]
    public async Task PasswordSet_IsExposedOnMeAndTokenResponses()
    {
        var session = await factory.SignInCustomerAsync();
        var client = factory.Client(session.AccessToken);
        (await (await client.GetAsync("/api/v1/me", Ct)).JsonAsync()).GetProperty("passwordSet").GetBoolean().ShouldBeFalse();
        var refreshedBefore = await (await factory.RefreshCustomerAsync(session.RefreshToken, session.DeviceId)).JsonAsync();
        refreshedBefore.GetProperty("customer").GetProperty("passwordSet").GetBoolean().ShouldBeFalse();

        (await factory.SetPasswordAsync(session.AccessToken, "12345678")).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await (await client.GetAsync("/api/v1/me", Ct)).JsonAsync()).GetProperty("passwordSet").GetBoolean().ShouldBeTrue();
        var updated = await client.PutAsJsonAsync("/api/v1/me", new { fullName = "سارة محمد" }, Ct);
        (await updated.JsonAsync()).GetProperty("passwordSet").GetBoolean().ShouldBeTrue();
        var refreshedAfter = await (await factory.RefreshCustomerAsync(refreshedBefore.GetProperty("refreshToken").GetString()!, session.DeviceId)).JsonAsync();
        refreshedAfter.GetProperty("customer").GetProperty("passwordSet").GetBoolean().ShouldBeTrue();

        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61));
        var verify = await factory.RequestOtpAsync(session.Phone);
        var verified = await factory.VerifyOtpAsync(verify.GetProperty("challengeId").GetGuid(), factory.Sms.LastCodeFor(IdentityTestHelpers.ToE164(session.Phone)), "device-x");
        var customer = (await verified.JsonAsync()).GetProperty("customer");
        customer.GetProperty("passwordSet").GetBoolean().ShouldBeTrue();
        customer.GetProperty("isNew").GetBoolean().ShouldBeFalse();
    }
}
