using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Zebda.Api.IntegrationTests.Infrastructure;

namespace Zebda.Api.IntegrationTests.Identity;

/// <summary>AC 3–4: phone normalisation, OTP request, per-phone and per-IP limits, concurrency.</summary>
[Collection(ApiCollection.Name)]
public class OtpRequestTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("0100{0}")]
    [InlineData("+20 100 {1} {2}")]
    [InlineData("00201 00{0}")]
    [InlineData("201-00{0}")]
    public async Task AcceptedFormats_NormaliseToE164(string format)
    {
        var suffix = System.Security.Cryptography.RandomNumberGenerator.GetInt32(0, 10_000_000).ToString("D7", System.Globalization.CultureInfo.InvariantCulture);
        var input = string.Format(System.Globalization.CultureInfo.InvariantCulture, format, suffix, suffix[..3], suffix[3..]);

        var body = await factory.RequestOtpAsync(input);

        factory.Sms.To("+20100" + suffix).ShouldHaveSingleItem();
        body.GetProperty("maskedPhone").GetString().ShouldBe($"+20 100 ••• {suffix[3..]}");
    }

    [Fact]
    public async Task ArabicIndicDigits_AreNormalised()
    {
        var local = IdentityTestHelpers.RandomLocalPhone();
        var arabic = string.Concat(local.Select(c => (char)('٠' + (c - '0'))));

        await factory.RequestOtpAsync(arabic);

        factory.Sms.To(IdentityTestHelpers.ToE164(local)).ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("01301234567")]
    [InlineData("0100123456")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task InvalidPhone_Returns400WithPhoneError(string phone)
    {
        var response = await factory.Client().PostAsJsonAsync("/api/v1/auth/otp/request", new { phone }, Ct);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "common.validation_failed");
        body.GetProperty("errors").GetProperty("phone")[0].GetString().ShouldBe("رقم الهاتف غير صحيح");
    }

    [Fact]
    public async Task ValidPhone_Returns200_SendsArabicSms_AndStoresOnlyTheHash()
    {
        var phone = IdentityTestHelpers.RandomLocalPhone();
        var e164 = IdentityTestHelpers.ToE164(phone);

        var body = await factory.RequestOtpAsync(phone);

        body.GetProperty("expiresInSeconds").GetInt32().ShouldBe(300);
        body.GetProperty("resendAfterSeconds").GetInt32().ShouldBe(60);
        body.GetProperty("maskedPhone").GetString().ShouldBe($"+20 {phone.Substring(1, 3)} ••• {phone[^4..]}");

        var sms = factory.Sms.To(e164).ShouldHaveSingleItem();
        var code = factory.Sms.LastCodeFor(e164);
        code.Length.ShouldBe(6);
        sms.Text.ShouldBe($"رمز التحقق في زبدة الهانم: {code}. صالح لمدة 5 دقائق. لا تشاركه مع أي شخص.");

        await using var db = factory.CreateDbContext();
        var challenge = await db.OtpChallenges.SingleAsync(c => c.Id == body.GetProperty("challengeId").GetGuid(), Ct);
        challenge.PhoneE164.ShouldBe(e164);
        challenge.CodeHash.Length.ShouldBe(32);
        challenge.CodeHash.ShouldNotBe(System.Text.Encoding.UTF8.GetBytes(code));
        (challenge.ExpiresAt - challenge.CreatedAt).ShouldBe(TimeSpan.FromMinutes(5));
        challenge.RequestIp.ShouldBe("127.0.0.1");
    }

    [Fact]
    public async Task SecondRequestWithin60Seconds_Returns429WithRetryAfter()
    {
        var phone = IdentityTestHelpers.RandomLocalPhone();
        await factory.RequestOtpAsync(phone);

        var response = await factory.Client().PostAsJsonAsync("/api/v1/auth/otp/request", new { phone }, Ct);

        var body = await response.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "auth.rate_limited");
        body.GetProperty("title").GetString().ShouldBe("طلبت رموزاً كثيرة، حاول مرة أخرى بعد قليل");
        var retryAfter = response.Headers.RetryAfter!.Delta!.Value;
        retryAfter.ShouldBeGreaterThan(TimeSpan.Zero);
        retryAfter.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(60));
    }

    [Fact]
    public async Task SixthRequestWithinAnHour_Returns429_EvenAfterResendWindows()
    {
        var phone = IdentityTestHelpers.RandomLocalPhone();
        using var travel = factory.Clock.Travel(TimeSpan.Zero);
        for (var i = 0; i < 5; i++)
        {
            await factory.RequestOtpAsync(phone);
            factory.Clock.Advance(TimeSpan.FromSeconds(61));
        }

        var sixth = await factory.Client().PostAsJsonAsync("/api/v1/auth/otp/request", new { phone }, Ct);

        await sixth.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "auth.rate_limited");
        sixth.Headers.RetryAfter!.Delta!.Value.ShouldBeGreaterThan(TimeSpan.FromMinutes(50));

        // The oldest challenge leaves the rolling hour → allowed again.
        factory.Clock.Advance(TimeSpan.FromMinutes(56));
        await factory.RequestOtpAsync(phone);
    }

    [Fact]
    public async Task ParallelFirstRequests_CreateExactlyOneChallenge()
    {
        var phone = IdentityTestHelpers.RandomLocalPhone();
        var client = factory.Client();

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => client.PostAsJsonAsync("/api/v1/auth/otp/request", new { phone }, Ct)));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests).ShouldBe(4);
        await using var db = factory.CreateDbContext();
        (await db.OtpChallenges.CountAsync(c => c.PhoneE164 == IdentityTestHelpers.ToE164(phone), Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task TwentyFirstRequestFromOneIp_Returns429CommonRateLimited()
    {
        await using var limited = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:Policies:otp-request:PermitLimit", "20"));
        var client = limited.CreateClient();
        client.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, "198.51.100.21");

        for (var i = 0; i < 20; i++)
        {
            var ok = await client.PostAsJsonAsync("/api/v1/auth/otp/request", new { phone = IdentityTestHelpers.RandomLocalPhone() }, Ct);
            ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var rejected = await client.PostAsJsonAsync("/api/v1/auth/otp/request", new { phone = IdentityTestHelpers.RandomLocalPhone() }, Ct);

        await rejected.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "common.rate_limited");
        rejected.Headers.RetryAfter.ShouldNotBeNull();

        // Another IP is not affected.
        var other = limited.CreateClient();
        other.DefaultRequestHeaders.Add(TestClientIpStartupFilter.HeaderName, "198.51.100.22");
        (await other.PostAsJsonAsync("/api/v1/auth/otp/request", new { phone = IdentityTestHelpers.RandomLocalPhone() }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
