using NSubstitute;
using Zebda.Application.Abstractions;
using Zebda.Application.Platform.Contracts;
using Zebda.Application.Platform.Settings;

namespace Zebda.Application.Tests.Platform;

public sealed class SettingsTests
{
    private static readonly DateTimeOffset Changed = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);
    private static readonly OtpSettings OtpDefaults = new(300, 5, 60, 5);

    private readonly ISettingsStore _store = Substitute.For<ISettingsStore>();
    private readonly IOtpSettingsDefaults _otpDefaults = Substitute.For<IOtpSettingsDefaults>();
    private readonly ICurrentActor _actor = Substitute.For<ICurrentActor>();

    public SettingsTests()
    {
        _otpDefaults.Defaults.Returns(OtpDefaults);
    }

    [Fact]
    public async Task AppSettings_WithoutRows_AreTheDefaults()
    {
        var settings = new AppSettings(_store, _otpDefaults);

        (await settings.GetDeliveryAsync(TestContext.Current.CancellationToken)).ShouldBe(new DeliverySettings(2500, 50_000, 15_000));
        (await settings.GetDiscountCapAsync(TestContext.Current.CancellationToken)).ShouldBe(new DiscountCapSettings(3000));
        (await settings.GetOtpAsync(TestContext.Current.CancellationToken)).ShouldBe(OtpDefaults);
        (await settings.GetRewardsAsync(TestContext.Current.CancellationToken)).ShouldBe(new RewardsSettings(90));
    }

    [Fact]
    public async Task AppSettings_ReadStoredCamelCaseJson()
    {
        _store.GetAsync(SettingKeys.Delivery, Arg.Any<CancellationToken>())
            .Returns(new StoredSetting("""{"flatFee":1000,"freeThreshold":40000,"minOrder":0}""", 5, Changed));
        _store.GetAsync(SettingKeys.DiscountCap, Arg.Any<CancellationToken>())
            .Returns(new StoredSetting("""{"maxPercentBp":0}""", 6, Changed));
        _store.GetAsync(SettingKeys.Otp, Arg.Any<CancellationToken>())
            .Returns(new StoredSetting("""{"ttlSeconds":120,"maxAttempts":3,"resendSeconds":30,"maxPerHour":20}""", 7, Changed));
        _store.GetAsync(SettingKeys.Rewards, Arg.Any<CancellationToken>())
            .Returns(new StoredSetting("""{"defaultExpiryDays":30}""", 8, Changed));
        var settings = new AppSettings(_store, _otpDefaults);

        (await settings.GetDeliveryAsync(TestContext.Current.CancellationToken)).ShouldBe(new DeliverySettings(1000, 40_000, 0));
        (await settings.GetDiscountCapAsync(TestContext.Current.CancellationToken)).ShouldBe(new DiscountCapSettings(0));
        (await settings.GetOtpAsync(TestContext.Current.CancellationToken)).ShouldBe(new OtpSettings(120, 3, 30, 20));
        (await settings.GetRewardsAsync(TestContext.Current.CancellationToken)).ShouldBe(new RewardsSettings(30));
    }

    [Fact]
    public async Task AdminGet_ReturnsVersions_ZeroForDefaults()
    {
        _store.GetAsync(SettingKeys.DiscountCap, Arg.Any<CancellationToken>())
            .Returns(new StoredSetting("""{"maxPercentBp":2500}""", 42, Changed));

        var response = await new AdminGetSettingsHandler(_store, _otpDefaults).HandleAsync(new AdminGetSettingsQuery(), TestContext.Current.CancellationToken);

        response.Delivery.ShouldBe(new DeliverySettingsResponse(2500, 50_000, 15_000, "0", null));
        response.DiscountCap.ShouldBe(new DiscountCapSettingsResponse(2500, "42", Changed.UtcDateTime));
        response.Otp.ShouldBe(new OtpSettingsResponse(300, 5, 60, 5, "0", null));
        response.Rewards.ShouldBe(new RewardsSettingsResponse(90, "0", null));
    }

    [Fact]
    public async Task Update_SavesCamelCaseJson_WithTheVersionAndActor()
    {
        var adminId = Guid.CreateVersion7();
        _actor.Id.Returns(adminId);
        _store.SaveAsync(SettingKeys.Delivery, Arg.Any<string>(), 4, adminId, Arg.Any<CancellationToken>())
            .Returns(new StoredSetting("{}", 9, Changed));

        var result = await new UpdateDeliverySettingsHandler(_store, _actor)
            .HandleAsync(new UpdateSettingCommand<DeliverySettingsRequest>(4, new DeliverySettingsRequest(0, 30_000, 10_000)), TestContext.Current.CancellationToken);

        result.Value.Version.ShouldBe(9u);
        result.Value.Value.ShouldBe(new DeliverySettingsResponse(0, 30_000, 10_000, "9", Changed.UtcDateTime));
        await _store.Received(1).SaveAsync(SettingKeys.Delivery, """{"flatFee":0,"freeThreshold":30000,"minOrder":10000}""", 4, adminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_LostRace_IsPreconditionFailed()
    {
        var cap = await new UpdateDiscountCapSettingsHandler(_store, _actor)
            .HandleAsync(new UpdateSettingCommand<DiscountCapSettingsRequest>(1, new DiscountCapSettingsRequest(2000)), TestContext.Current.CancellationToken);
        var otp = await new UpdateOtpSettingsHandler(_store, _actor)
            .HandleAsync(new UpdateSettingCommand<OtpSettingsRequest>(1, new OtpSettingsRequest(120, 3, 30, 3)), TestContext.Current.CancellationToken);

        cap.Error.ShouldBe(SettingResponses.PreconditionFailed);
        otp.Error.Code.ShouldBe("common.precondition_failed");
    }

    [Fact]
    public async Task UpdateOtp_And_DiscountCap_ReturnTheSavedValues()
    {
        _store.SaveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<uint>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new StoredSetting("{}", 3, Changed));

        var cap = await new UpdateDiscountCapSettingsHandler(_store, _actor)
            .HandleAsync(new UpdateSettingCommand<DiscountCapSettingsRequest>(0, new DiscountCapSettingsRequest(2000)), TestContext.Current.CancellationToken);
        var otp = await new UpdateOtpSettingsHandler(_store, _actor)
            .HandleAsync(new UpdateSettingCommand<OtpSettingsRequest>(0, new OtpSettingsRequest(120, 3, 30, 3)), TestContext.Current.CancellationToken);

        cap.Value.Value.MaxPercentBp.ShouldBe(2000);
        otp.Value.Value.ShouldBe(new OtpSettingsResponse(120, 3, 30, 3, "3", Changed.UtcDateTime));
    }

    [Fact]
    public async Task UpdateRewards_SavesTheDays_AndALostRaceIsPreconditionFailed()
    {
        var handler = new UpdateRewardsSettingsHandler(_store, _actor);
        _store.SaveAsync(SettingKeys.Rewards, """{"defaultExpiryDays":30}""", 4, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new StoredSetting("{}", 9, Changed));

        var saved = await handler.HandleAsync(new UpdateSettingCommand<RewardsSettingsRequest>(4, new RewardsSettingsRequest(30)), TestContext.Current.CancellationToken);
        var lost = await handler.HandleAsync(new UpdateSettingCommand<RewardsSettingsRequest>(3, new RewardsSettingsRequest(30)), TestContext.Current.CancellationToken);

        saved.Value.Value.ShouldBe(new RewardsSettingsResponse(30, "9", Changed.UtcDateTime));
        lost.Error.ShouldBe(SettingResponses.PreconditionFailed);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3650, true)]
    [InlineData(0, false)]
    [InlineData(3651, false)]
    public void RewardsValidator_Range(int days, bool valid) =>
        new RewardsSettingsRequestValidator().Validate(new RewardsSettingsRequest(days)).IsValid.ShouldBe(valid);

    [Theory]
    [InlineData(0, 0, 0, true)]
    [InlineData(100_000, 10_000_000, 10_000_000, true)]
    [InlineData(100_001, 50_000, 15_000, false)]
    [InlineData(-1, 50_000, 15_000, false)]
    [InlineData(2500, 10_000_001, 15_000, false)]
    [InlineData(2500, 50_000, -1, false)]
    [InlineData(2500, 10_000, 15_000, false)]
    public void DeliveryValidator_Ranges(long flatFee, long freeThreshold, long minOrder, bool valid) =>
        new DeliverySettingsRequestValidator().Validate(new DeliverySettingsRequest(flatFee, freeThreshold, minOrder)).IsValid.ShouldBe(valid);

    [Fact]
    public void DeliveryValidator_ThresholdBelowMinimum_HasItsOwnMessage()
    {
        var result = new DeliverySettingsRequestValidator().Validate(new DeliverySettingsRequest(2500, 10_000, 15_000));

        result.Errors.Single().PropertyName.ShouldBe("FreeThreshold");
        result.Errors.Single().ErrorMessage.ShouldBe("حد التوصيل المجاني يجب ألا يقل عن الحد الأدنى للطلب");
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(10_000, true)]
    [InlineData(-1, false)]
    [InlineData(10_001, false)]
    public void DiscountCapValidator_Range(int bp, bool valid) =>
        new DiscountCapSettingsRequestValidator().Validate(new DiscountCapSettingsRequest(bp)).IsValid.ShouldBe(valid);

    [Theory]
    [InlineData(60, 3, 30, 3, true)]
    [InlineData(900, 10, 300, 20, true)]
    [InlineData(59, 3, 30, 3, false)]
    [InlineData(901, 3, 30, 3, false)]
    [InlineData(60, 2, 30, 3, false)]
    [InlineData(60, 11, 30, 3, false)]
    [InlineData(60, 3, 29, 3, false)]
    [InlineData(60, 3, 301, 3, false)]
    [InlineData(60, 3, 30, 2, false)]
    [InlineData(60, 3, 30, 21, false)]
    public void OtpValidator_Ranges(int ttl, int attempts, int resend, int perHour, bool valid) =>
        new OtpSettingsRequestValidator().Validate(new OtpSettingsRequest(ttl, attempts, resend, perHour)).IsValid.ShouldBe(valid);
}
