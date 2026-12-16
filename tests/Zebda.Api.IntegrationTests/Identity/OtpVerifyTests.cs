using System.Net;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Domain.Identity;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 5–6: OTP verification, attempts, expiry, customer creation, blocked and pending-deletion customers.</summary>
[Collection(ApiCollection.Name)]
public class OtpVerifyTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(Guid ChallengeId, string Code, string Phone)> NewChallengeAsync()
    {
        var phone = IdentityTestHelpers.RandomLocalPhone();
        var body = await factory.RequestOtpAsync(phone);
        return (body.GetProperty("challengeId").GetGuid(), factory.Sms.LastCodeFor(IdentityTestHelpers.ToE164(phone)), phone);
    }

    private static string WrongCode(string code) => code == "000000" ? "111111" : "000000";

    private async Task<int> AttemptsAsync(Guid challengeId)
    {
        await using var db = factory.CreateDbContext();
        return (await db.OtpChallenges.SingleAsync(c => c.Id == challengeId, Ct)).Attempts;
    }

    [Fact]
    public async Task WrongCode_Returns422Invalid_AndCountsTheAttempt()
    {
        var (challengeId, code, _) = await NewChallengeAsync();

        var response = await factory.VerifyOtpAsync(challengeId, WrongCode(code), "device-1");

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.otp_invalid");
        body.GetProperty("title").GetString().ShouldBe("رمز التحقق غير صحيح");
        (await AttemptsAsync(challengeId)).ShouldBe(1);
    }

    [Fact]
    public async Task AfterFiveWrongCodes_TheCorrectCode_Returns422TooManyAttempts()
    {
        var (challengeId, code, _) = await NewChallengeAsync();
        for (var i = 0; i < 5; i++)
        {
            await (await factory.VerifyOtpAsync(challengeId, WrongCode(code), "device-1")).ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.otp_invalid");
        }

        var response = await factory.VerifyOtpAsync(challengeId, code, "device-1");

        await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.otp_too_many_attempts");
        (await AttemptsAsync(challengeId)).ShouldBe(5);
    }

    [Fact]
    public async Task TenParallelWrongCodes_NeverExceedFiveAttempts()
    {
        var (challengeId, code, _) = await NewChallengeAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => factory.VerifyOtpAsync(challengeId, WrongCode(code), "device-1")));

        responses.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).ShouldBe(10);
        (await AttemptsAsync(challengeId)).ShouldBe(5);
    }

    [Fact]
    public async Task ExpiredChallenge_Returns422Expired()
    {
        var (challengeId, code, _) = await NewChallengeAsync();
        using var travel = factory.Clock.Travel(TimeSpan.FromMinutes(5));

        var response = await factory.VerifyOtpAsync(challengeId, code, "device-1");

        await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.otp_expired");
    }

    [Fact]
    public async Task UnknownChallenge_Returns422Expired()
    {
        var response = await factory.VerifyOtpAsync(Guid.CreateVersion7(), "123456", "device-1");

        await response.ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.otp_expired");
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("abcdef")]
    [InlineData("1234567")]
    public async Task MalformedCode_Returns400(string code)
    {
        var response = await factory.VerifyOtpAsync(Guid.CreateVersion7(), code, "device-1");

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        body.GetProperty("errors").TryGetProperty("code", out _).ShouldBeTrue();
    }

    [Fact]
    public async Task CorrectCode_CreatesCustomerDeviceAndRefreshToken_AndConsumesTheChallenge()
    {
        var (challengeId, code, phone) = await NewChallengeAsync();
        var arabicCode = string.Concat(code.Select(c => (char)('٠' + (c - '0'))));

        var response = await factory.VerifyOtpAsync(challengeId, arabicCode, "device-abc");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.JsonAsync();
        var customer = body.GetProperty("customer");
        customer.GetProperty("isNew").GetBoolean().ShouldBeTrue();
        customer.GetProperty("profileComplete").GetBoolean().ShouldBeFalse();
        customer.GetProperty("fullName").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        body.GetProperty("accessTokenExpiresAt").GetString()!.ShouldEndWith("Z");
        var refreshToken = body.GetProperty("refreshToken").GetString()!;

        await using var db = factory.CreateDbContext();
        var id = customer.GetProperty("id").GetGuid();
        var stored = await db.Customers.Include(c => c.Devices).SingleAsync(c => c.Id == id, Ct);
        stored.PhoneE164.ShouldBe(IdentityTestHelpers.ToE164(phone));
        stored.Status.ShouldBe(CustomerStatus.Active);
        stored.SignupChannel.ShouldBe(SignupChannel.App);
        stored.Devices.ShouldHaveSingleItem().DeviceIdHash.ShouldBe(IdentityTestHelpers.Sha256("device-abc"));
        stored.Devices.Single().Platform.ShouldBe(DevicePlatform.Android);

        var token = await db.RefreshTokens.SingleAsync(t => t.CustomerId == id, Ct);
        token.TokenHash.ShouldBe(IdentityTestHelpers.Sha256(refreshToken));
        token.DeviceId.ShouldBe("device-abc");
        (await db.OtpChallenges.SingleAsync(c => c.Id == challengeId, Ct)).ConsumedAt.ShouldNotBeNull();

        // A consumed challenge can't be reused.
        await (await factory.VerifyOtpAsync(challengeId, code, "device-abc")).ShouldBeProblemAsync(HttpStatusCode.UnprocessableEntity, "auth.otp_expired");
    }

    [Fact]
    public async Task WebPlatform_SignsUpWithWebChannel_AndIosIsStoredAsIos()
    {
        var web = await factory.SignInCustomerAsync(platform: "Web");
        var ios = await factory.SignInCustomerAsync(platform: "iOS");

        await using var db = factory.CreateDbContext();
        (await db.Customers.SingleAsync(c => c.Id == web.CustomerId, Ct)).SignupChannel.ShouldBe(SignupChannel.Web);
        (await db.CustomerDevices.SingleAsync(d => d.CustomerId == ios.CustomerId, Ct)).Platform.ShouldBe(DevicePlatform.Ios);
        (await factory.QueryAsync($"SELECT platform FROM identity.customer_devices WHERE customer_id = '{ios.CustomerId}'", r => r.GetString(0))).ShouldBe(["iOS"]);
    }

    [Fact]
    public async Task LaterVerify_ForSamePhone_ReturnsSameCustomer_NotNew()
    {
        var first = await factory.SignInCustomerAsync();
        factory.Clock.Advance(TimeSpan.FromSeconds(61));
        try
        {
            var challenge = await factory.RequestOtpAsync(first.Phone);
            var response = await factory.VerifyOtpAsync(challenge.GetProperty("challengeId").GetGuid(), factory.Sms.LastCodeFor(IdentityTestHelpers.ToE164(first.Phone)), "device-2");

            var customer = (await response.JsonAsync()).GetProperty("customer");
            customer.GetProperty("isNew").GetBoolean().ShouldBeFalse();
            customer.GetProperty("id").GetGuid().ShouldBe(first.CustomerId);
        }
        finally
        {
            factory.Clock.Reset();
        }
    }

    [Fact]
    public async Task BlockedCustomer_Returns403Blocked()
    {
        var session = await factory.SignInCustomerAsync();
        await factory.SetCustomerStatusAsync(session.CustomerId, CustomerStatus.Blocked);
        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61));
        var challenge = await factory.RequestOtpAsync(session.Phone);

        var response = await factory.VerifyOtpAsync(challenge.GetProperty("challengeId").GetGuid(), factory.Sms.LastCodeFor(IdentityTestHelpers.ToE164(session.Phone)), session.DeviceId);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "customer.blocked");
        body.GetProperty("title").GetString().ShouldBe("تم إيقاف حسابك، تواصل مع خدمة العملاء");
    }

    [Fact]
    public async Task PendingDeletionCustomer_IsReactivated()
    {
        var session = await factory.SignInCustomerAsync();
        await factory.SetCustomerStatusAsync(session.CustomerId, CustomerStatus.PendingDeletion, DateTimeOffset.UtcNow);
        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61));
        var challenge = await factory.RequestOtpAsync(session.Phone);

        var response = await factory.VerifyOtpAsync(challenge.GetProperty("challengeId").GetGuid(), factory.Sms.LastCodeFor(IdentityTestHelpers.ToE164(session.Phone)), session.DeviceId);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.JsonAsync()).GetProperty("customer").GetProperty("isNew").GetBoolean().ShouldBeFalse();
        await using var db = factory.CreateDbContext();
        var customer = await db.Customers.SingleAsync(c => c.Id == session.CustomerId, Ct);
        customer.Status.ShouldBe(CustomerStatus.Active);
        customer.DeletionRequestedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Verify_MarksTheCustomerVerified_Once_AndReportsNoPassword()
    {
        // AUTH (D-055) AC 2.
        using var travel = factory.Clock.Travel(TimeSpan.Zero);
        var (challengeId, code, phone) = await NewChallengeAsync();
        var verifiedAt = factory.Clock.GetUtcNow();

        var response = await factory.VerifyOtpAsync(challengeId, code, "device-v");

        var customer = (await response.JsonAsync()).GetProperty("customer");
        customer.GetProperty("isNew").GetBoolean().ShouldBeTrue();
        customer.GetProperty("passwordSet").GetBoolean().ShouldBeFalse();
        var id = customer.GetProperty("id").GetGuid();
        Customer stored;
        await using (var db = factory.CreateDbContext())
        {
            stored = await db.Customers.AsNoTracking().SingleAsync(c => c.Id == id, Ct);
        }

        stored.IsVerified.ShouldBeTrue();
        stored.VerifiedAt!.Value.ShouldBeInRange(verifiedAt, verifiedAt.AddSeconds(10));
        stored.PasswordHash.ShouldBeNull();

        // A later verification keeps the first verified_at.
        factory.Clock.Advance(TimeSpan.FromMinutes(5));
        var again = await factory.SignInCustomerAsync(phone);
        again.CustomerId.ShouldBe(id);
        await using var after = factory.CreateDbContext();
        (await after.Customers.AsNoTracking().SingleAsync(c => c.Id == id, Ct)).VerifiedAt.ShouldBe(stored.VerifiedAt);
    }

    [Fact]
    public async Task VerifyToken_CarriesOtpAmrAndAuthTime()
    {
        // AUTH (D-055) AC 3.
        var session = await factory.SignInCustomerAsync();

        var payload = IdentityTestHelpers.JwtPayload(session.AccessToken);

        payload.GetProperty("amr").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Array);
        payload.GetProperty("amr").EnumerateArray().Select(a => a.GetString()).ShouldBe(["otp"]);
        payload.GetProperty("auth_time").GetInt64().ShouldBe(payload.GetProperty("iat").GetInt64());
        await using var db = factory.CreateDbContext();
        var verifiedAt = (await db.Customers.AsNoTracking().SingleAsync(c => c.Id == session.CustomerId, Ct)).VerifiedAt!.Value;
        payload.GetProperty("auth_time").GetInt64().ShouldBeInRange(verifiedAt.ToUnixTimeSeconds(), verifiedAt.ToUnixTimeSeconds() + 1);
    }

    [Fact]
    public async Task Verify_DoesNotTouchThePasswordOrItsLockout()
    {
        var session = await factory.SignInCustomerWithPasswordAsync("Kept-Pass-1");
        await factory.PasswordLoginAsync(session.Phone, "Wrong-Pass-1");
        using var travel = factory.Clock.Travel(TimeSpan.FromSeconds(61));

        await factory.SignInCustomerAsync(session.Phone);

        await using var db = factory.CreateDbContext();
        var stored = await db.Customers.AsNoTracking().SingleAsync(c => c.Id == session.CustomerId, Ct);
        stored.PasswordHash.ShouldNotBeNull();
        stored.FailedLoginCount.ShouldBe(1);
        (await factory.PasswordLoginAsync(session.Phone, "Kept-Pass-1")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
