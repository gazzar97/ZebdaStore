using Bunit;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Zebda.Admin.Components.Pages;
using Zebda.Admin.Components.Shared;
using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>P3 AC 21: A13 settings — defaults, read-only without write, EGP/percent conversion, If-Match and 412.</summary>
public sealed class SettingsPageTests : ComponentTestBase
{
    private IRenderedComponent<ProvidersHost> RenderSettings(AdminSettingsResponse settings)
    {
        Api.AdminGetSettingsAsync(Arg.Any<CancellationToken>()).Returns(settings);
        var host = RenderWithProviders<Settings>();
        host.WaitForAssertion(() => host.FindAll(".settings-delivery").Count.ShouldBe(1));
        return host;
    }

    [Fact]
    public void Reader_SeesValuesInEgpAndPercent_ReadOnly_WithTheDefaultLabel()
    {
        SignInWith(AdminPermissions.SettingsRead);

        var host = RenderSettings(MarketingFakes.Settings());

        host.Find(".field-flat-fee input").GetAttribute("value").ShouldBe("25.00");
        host.Find(".field-free-threshold input").GetAttribute("value").ShouldBe("500.00");
        host.Find(".field-min-order input").GetAttribute("value").ShouldBe("150.00");
        host.Find(".field-max-percent input").GetAttribute("value").ShouldBe("30");
        host.Find(".field-flat-fee input").HasAttribute("readonly").ShouldBeTrue();
        host.FindAll(".save-delivery, .save-discount-cap, .save-otp, .save-rewards").ShouldBeEmpty();
        host.Find(".field-expiry-days input").GetAttribute("value").ShouldBe("90");
        host.Find(".field-expiry-days input").HasAttribute("readonly").ShouldBeTrue();
        host.FindAll(".last-change").Count.ShouldBe(4);
        host.FindAll(".last-change").Select(e => System.Net.WebUtility.HtmlDecode(e.TextContent)).ShouldAllBe(t => t == Settings.DefaultValue);
    }

    [Fact]
    public void LastChange_ShowsCairoTime_WhenSaved()
    {
        Settings.LastChange(null).ShouldBe("القيمة الافتراضية");
        Settings.LastChange(new DateTimeOffset(2026, 12, 12, 8, 0, 0, TimeSpan.Zero)).ShouldStartWith("آخر تعديل: ");
    }

    [Fact]
    public void SaveDelivery_SendsPiastres_WithTheVersionAsIfMatch_AllowingZero()
    {
        SignInWith(AdminPermissions.SettingsRead, AdminPermissions.SettingsWrite);
        Api.AdminUpdateDeliverySettingsAsync(Arg.Any<string>(), Arg.Any<DeliverySettingsRequest?>(), Arg.Any<CancellationToken>())
            .Returns(FakeApi.Versioned(new DeliverySettingsResponse { FlatFee = 0, FreeThreshold = 40000, MinOrder = 0, Version = "18", UpdatedAt = DateTimeOffset.UtcNow }, "\"18\""));
        var host = RenderSettings(MarketingFakes.Settings(DateTimeOffset.UtcNow));

        host.Find(".field-flat-fee input").Change("0");
        host.Find(".field-free-threshold input").Change("400");
        host.Find(".field-min-order input").Change("0");
        host.Find(".save-delivery").Click();

        host.WaitForAssertion(() => Api.Received(1).AdminUpdateDeliverySettingsAsync(
            "\"17\"",
            Arg.Is<DeliverySettingsRequest?>(r => r!.FlatFee == 0 && r.FreeThreshold == 40000 && r.MinOrder == 0),
            Arg.Any<CancellationToken>()));
        host.WaitForAssertion(() => TextOf(host).ShouldContain("تم حفظ الإعدادات"));
    }

    [Fact]
    public void SaveDelivery_InvalidAmount_IsAFieldError_WithoutACall()
    {
        SignInWith(AdminPermissions.SettingsRead, AdminPermissions.SettingsWrite);
        var host = RenderSettings(MarketingFakes.Settings());

        host.Find(".field-flat-fee input").Change("abc");
        host.Find(".save-delivery").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain(Settings.AmountRangeError));
        Api.DidNotReceive().AdminUpdateDeliverySettingsAsync(Arg.Any<string>(), Arg.Any<DeliverySettingsRequest?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void SaveDelivery_ServerFieldError_IsShownOnTheField()
    {
        SignInWith(AdminPermissions.SettingsRead, AdminPermissions.SettingsWrite);
        Api.AdminUpdateDeliverySettingsAsync(Arg.Any<string>(), Arg.Any<DeliverySettingsRequest?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(400, "common.validation_failed", "البيانات غير صحيحة", """{"freeThreshold":["حد التوصيل المجاني يجب ألا يقل عن الحد الأدنى للطلب"]}"""));
        var host = RenderSettings(MarketingFakes.Settings());

        host.Find(".field-free-threshold input").Change("100");
        host.Find(".save-delivery").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("حد التوصيل المجاني يجب ألا يقل عن الحد الأدنى للطلب"));
    }

    [Fact]
    public void SaveDiscountCap_SendsBasisPoints_And412Reloads()
    {
        SignInWith(AdminPermissions.SettingsRead, AdminPermissions.SettingsWrite);
        Api.AdminUpdateDiscountCapSettingsAsync(Arg.Any<string>(), Arg.Any<DiscountCapSettingsRequest?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(412, "common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى"));
        var host = RenderSettings(MarketingFakes.Settings());

        host.Find(".field-max-percent input").Change("22.5");
        host.Find(".save-discount-cap").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("تم تعديل البيانات من مستخدم آخر"));
        Api.Received(1).AdminUpdateDiscountCapSettingsAsync("\"0\"", Arg.Is<DiscountCapSettingsRequest?>(r => r!.MaxPercentBp == 2250), Arg.Any<CancellationToken>());
        host.WaitForAssertion(() => Api.Received(2).AdminGetSettingsAsync(Arg.Any<CancellationToken>()));
    }

    [Fact]
    public void SaveDiscountCap_InvalidPercent_IsAFieldError()
    {
        SignInWith(AdminPermissions.SettingsRead, AdminPermissions.SettingsWrite);
        var host = RenderSettings(MarketingFakes.Settings());

        host.Find(".field-max-percent input").Change("101");
        host.Find(".save-discount-cap").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain(Settings.PercentRangeError));
        Api.DidNotReceive().AdminUpdateDiscountCapSettingsAsync(Arg.Any<string>(), Arg.Any<DiscountCapSettingsRequest?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void SaveOtp_SendsTheNumbers()
    {
        SignInWith(AdminPermissions.SettingsRead, AdminPermissions.SettingsWrite);
        Api.AdminUpdateOtpSettingsAsync(Arg.Any<string>(), Arg.Any<OtpSettingsRequest?>(), Arg.Any<CancellationToken>())
            .Returns(FakeApi.Versioned(new OtpSettingsResponse { TtlSeconds = 120, MaxAttempts = 5, ResendSeconds = 60, MaxPerHour = 5, Version = "3" }, "\"3\""));
        var host = RenderSettings(MarketingFakes.Settings());

        host.Find(".field-ttl input").Change("120");
        host.Find(".save-otp").Click();

        host.WaitForAssertion(() => Api.Received(1).AdminUpdateOtpSettingsAsync(
            "\"0\"",
            Arg.Is<OtpSettingsRequest?>(r => r!.TtlSeconds == 120 && r.MaxAttempts == 5 && r.ResendSeconds == 60 && r.MaxPerHour == 5),
            Arg.Any<CancellationToken>()));
    }

    // P5 A4b AC 6
    [Fact]
    public void RewardsCard_IsTheLast_AndSaysWhatItAffects()
    {
        SignInWith(AdminPermissions.SettingsRead, AdminPermissions.SettingsWrite);

        var host = RenderSettings(MarketingFakes.Settings());

        host.FindAll("h2").Select(h => System.Net.WebUtility.HtmlDecode(h.TextContent)).ShouldBe(["التوصيل", "سقف الخصومات", "رمز التحقق", "المكافآت"]);
        var card = System.Net.WebUtility.HtmlDecode(host.Find(".settings-rewards").TextContent);
        card.ShouldContain("صلاحية الرصيد الافتراضية (يوم)");
        card.ShouldContain("يُطبَّق على الرصيد الذي يُضاف بعد الحفظ فقط");
        card.ShouldContain(Settings.DefaultValue);
    }

    [Fact]
    public void SaveRewards_SendsTheDays_WithTheVersionAsIfMatch_AndTheNextSaveUsesTheNewOne()
    {
        SignInWith(AdminPermissions.SettingsRead, AdminPermissions.SettingsWrite);
        Api.AdminUpdateRewardsSettingsAsync(Arg.Any<string>(), Arg.Any<RewardsSettingsRequest?>(), Arg.Any<CancellationToken>())
            .Returns(new RewardsSettingsResponse { DefaultExpiryDays = 30, Version = "42", UpdatedAt = new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero) });
        var host = RenderSettings(MarketingFakes.Settings());

        host.Find(".field-expiry-days input").Change("30");
        host.Find(".save-rewards").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("تم حفظ الإعدادات"));
        Api.Received(1).AdminUpdateRewardsSettingsAsync("\"0\"", Arg.Is<RewardsSettingsRequest?>(r => r!.DefaultExpiryDays == 30), Arg.Any<CancellationToken>());
        System.Net.WebUtility.HtmlDecode(host.Find(".settings-rewards .last-change").TextContent).ShouldBe("آخر تعديل: 2026/12/23 12:00");
        host.Find(".save-rewards").Click();
        host.WaitForAssertion(() => Api.Received(1).AdminUpdateRewardsSettingsAsync("\"42\"", Arg.Any<RewardsSettingsRequest?>(), Arg.Any<CancellationToken>()));
    }

    /// <summary>The page does not know the range: it sends the number as typed and shows the API's answer.</summary>
    [Fact]
    public void SaveRewards_ServerFieldError_IsShownOnTheField()
    {
        SignInWith(AdminPermissions.SettingsRead, AdminPermissions.SettingsWrite);
        Api.AdminUpdateRewardsSettingsAsync(Arg.Any<string>(), Arg.Any<RewardsSettingsRequest?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(400, "common.validation_failed", "البيانات غير صحيحة", """{"defaultExpiryDays":["المدة من 1 إلى 3650 يوماً"]}"""));
        var host = RenderSettings(MarketingFakes.Settings());

        host.Find(".field-expiry-days input").Change("3651");
        host.Find(".save-rewards").Click();

        host.WaitForAssertion(() => System.Net.WebUtility.HtmlDecode(host.Find(".settings-rewards").TextContent).ShouldContain("المدة من 1 إلى 3650 يوماً"));
        Api.Received(1).AdminUpdateRewardsSettingsAsync(Arg.Any<string>(), Arg.Is<RewardsSettingsRequest?>(r => r!.DefaultExpiryDays == 3651), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void SaveRewards_412_ReloadsTheSettings()
    {
        SignInWith(AdminPermissions.SettingsRead, AdminPermissions.SettingsWrite);
        Api.AdminUpdateRewardsSettingsAsync(Arg.Any<string>(), Arg.Any<RewardsSettingsRequest?>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(FakeApi.Problem(412, "common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى"));
        var host = RenderSettings(MarketingFakes.Settings());
        var changed = MarketingFakes.Settings();
        changed.Rewards.DefaultExpiryDays = 60;
        Api.AdminGetSettingsAsync(Arg.Any<CancellationToken>()).Returns(changed);

        host.Find(".field-expiry-days input").Change("30");
        host.Find(".save-rewards").Click();

        host.WaitForAssertion(() => TextOf(host).ShouldContain("تم تعديل البيانات من مستخدم آخر"));
        host.WaitForAssertion(() => host.Find(".field-expiry-days input").GetAttribute("value").ShouldBe("60"));
    }
}

/// <summary>Basis-point display and input (A10, A13).</summary>
public sealed class PercentFormatTests
{
    [Theory]
    [InlineData(1000, "10%")]
    [InlineData(1250, "12.5%")]
    [InlineData(1255, "12.55%")]
    [InlineData(0, "0%")]
    [InlineData(10000, "100%")]
    public void Format(long bp, string expected) => PercentFormat.Format(bp).ShouldBe(expected);

    [Theory]
    [InlineData("10", 1000)]
    [InlineData(" 12.5 ", 1250)]
    [InlineData("12.55%", 1255)]
    [InlineData("١٢٫٥", 1250)]
    [InlineData("٣٠٪", 3000)]
    [InlineData("0", 0)]
    [InlineData("100", 10000)]
    public void TryParse_Valid(string text, int expected)
    {
        PercentFormat.TryParse(text, out var bp).ShouldBeTrue();
        bp.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("12.345")]
    [InlineData("100.01")]
    [InlineData("-5")]
    public void TryParse_Invalid(string? text) => PercentFormat.TryParse(text, out _).ShouldBeFalse();
}
