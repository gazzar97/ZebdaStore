using Zebda.Application.Identity;
using Zebda.Application.Identity.Auth;
using Zebda.Application.Platform.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Application.Tests.Identity;

/// <summary>Per-phone OTP limits (docs/06 §2.1) and the SMS text.</summary>
public class OtpRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
    private static readonly OtpOptions Options = new();
    private static readonly OtpSettings Settings = new(Options.TtlSeconds, Options.MaxAttempts, Options.ResendSeconds, Options.MaxPerHour);

    [Fact]
    public void Defaults_MatchTheContract()
    {
        Settings.TtlSeconds.ShouldBe(300);
        Settings.MaxAttempts.ShouldBe(5);
        Settings.ResendSeconds.ShouldBe(60);
        Settings.MaxPerHour.ShouldBe(5);
    }

    [Fact]
    public void NoRecentChallenge_IsAllowed() =>
        RequestOtpHandler.CheckLimits([], Now, Settings).ShouldBeNull();

    [Fact]
    public void WithinTheResendWindow_IsRateLimited_WithTheRemainingSeconds()
    {
        var error = RequestOtpHandler.CheckLimits([Now.AddSeconds(-20)], Now, Settings);

        error.ShouldNotBeNull();
        error.Code.ShouldBe("auth.rate_limited");
        error.Type.ShouldBe(ErrorType.TooManyRequests);
        error.RetryAfter.ShouldBe(TimeSpan.FromSeconds(40));
    }

    [Fact]
    public void AfterTheResendWindow_IsAllowed() =>
        RequestOtpHandler.CheckLimits([Now.AddSeconds(-60)], Now, Settings).ShouldBeNull();

    [Fact]
    public void FifthChallengeInTheHour_BlocksTheSixth_UntilTheOldestLeavesTheWindow()
    {
        DateTimeOffset[] recent = [Now.AddMinutes(-50), Now.AddMinutes(-40), Now.AddMinutes(-30), Now.AddMinutes(-20), Now.AddMinutes(-10)];

        var error = RequestOtpHandler.CheckLimits(recent, Now, Settings);

        error.ShouldNotBeNull();
        error.Code.ShouldBe("auth.rate_limited");
        error.RetryAfter.ShouldBe(TimeSpan.FromMinutes(10));
        RequestOtpHandler.CheckLimits(recent[1..], Now, Settings).ShouldBeNull();
    }

    [Fact]
    public void SmsText_IsArabic_WithTheCodeAndTheValidity()
    {
        var text = RequestOtpHandler.BuildText("123456", TimeSpan.FromSeconds(300));

        text.ShouldBe("رمز التحقق في زبدة الهانم: 123456. صالح لمدة 5 دقائق. لا تشاركه مع أي شخص.");
    }

    [Theory]
    [InlineData("123456", "123456")]
    [InlineData(" ١٢٣٤٥٦ ", "123456")]
    [InlineData("۱۲۳۴۵۶", "123456")]
    [InlineData("12345", null)]
    [InlineData("1234567", null)]
    [InlineData("12a456", null)]
    [InlineData(null, null)]
    public void OtpCode_Normalize(string? input, string? expected) => OtpCode.Normalize(input).ShouldBe(expected);
}
