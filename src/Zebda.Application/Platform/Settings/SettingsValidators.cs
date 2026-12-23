using FluentValidation;

namespace Zebda.Application.Platform.Settings;

/// <summary>Ranges of 06 §3.6.</summary>
public static class SettingRanges
{
    public const long MaxFlatFee = 100_000;
    public const long MaxAmount = 10_000_000;
    public const int MaxPercentBp = 10_000;
    public const int MinTtlSeconds = 60;
    public const int MaxTtlSeconds = 900;
    public const int MinAttempts = 3;
    public const int MaxAttempts = 10;
    public const int MinResendSeconds = 30;
    public const int MaxResendSeconds = 300;
    public const int MinPerHour = 3;
    public const int MaxPerHour = 20;
    public const int MinExpiryDays = 1;
    public const int MaxExpiryDays = 3650;
}

public sealed class DeliverySettingsRequestValidator : AbstractValidator<DeliverySettingsRequest>
{
    public DeliverySettingsRequestValidator()
    {
        RuleFor(r => r.FlatFee).InclusiveBetween(0, SettingRanges.MaxFlatFee)
            .WithMessage("رسوم التوصيل يجب أن تكون بين 0 و1,000 جنيه");
        RuleFor(r => r.MinOrder).InclusiveBetween(0, SettingRanges.MaxAmount)
            .WithMessage("الحد الأدنى للطلب يجب أن يكون بين 0 و100,000 جنيه");
        RuleFor(r => r.FreeThreshold).InclusiveBetween(0, SettingRanges.MaxAmount)
            .WithMessage("حد التوصيل المجاني يجب أن يكون بين 0 و100,000 جنيه");
        RuleFor(r => r.FreeThreshold).GreaterThanOrEqualTo(r => r.MinOrder)
            .When(r => r.FreeThreshold is >= 0 and <= SettingRanges.MaxAmount)
            .WithMessage("حد التوصيل المجاني يجب ألا يقل عن الحد الأدنى للطلب");
    }
}

public sealed class DiscountCapSettingsRequestValidator : AbstractValidator<DiscountCapSettingsRequest>
{
    public DiscountCapSettingsRequestValidator()
    {
        RuleFor(r => r.MaxPercentBp).InclusiveBetween(0, SettingRanges.MaxPercentBp)
            .WithMessage("سقف الخصومات يجب أن يكون بين 0% و100%");
    }
}

public sealed class OtpSettingsRequestValidator : AbstractValidator<OtpSettingsRequest>
{
    public OtpSettingsRequestValidator()
    {
        RuleFor(r => r.TtlSeconds).InclusiveBetween(SettingRanges.MinTtlSeconds, SettingRanges.MaxTtlSeconds)
            .WithMessage($"صلاحية الرمز يجب أن تكون بين {SettingRanges.MinTtlSeconds} و{SettingRanges.MaxTtlSeconds} ثانية");
        RuleFor(r => r.MaxAttempts).InclusiveBetween(SettingRanges.MinAttempts, SettingRanges.MaxAttempts)
            .WithMessage($"عدد المحاولات يجب أن يكون بين {SettingRanges.MinAttempts} و{SettingRanges.MaxAttempts}");
        RuleFor(r => r.ResendSeconds).InclusiveBetween(SettingRanges.MinResendSeconds, SettingRanges.MaxResendSeconds)
            .WithMessage($"المدة بين إعادة الإرسال يجب أن تكون بين {SettingRanges.MinResendSeconds} و{SettingRanges.MaxResendSeconds} ثانية");
        RuleFor(r => r.MaxPerHour).InclusiveBetween(SettingRanges.MinPerHour, SettingRanges.MaxPerHour)
            .WithMessage($"عدد الرموز في الساعة يجب أن يكون بين {SettingRanges.MinPerHour} و{SettingRanges.MaxPerHour}");
    }
}

public sealed class RewardsSettingsRequestValidator : AbstractValidator<RewardsSettingsRequest>
{
    public RewardsSettingsRequestValidator()
    {
        RuleFor(r => r.DefaultExpiryDays).InclusiveBetween(SettingRanges.MinExpiryDays, SettingRanges.MaxExpiryDays)
            .WithMessage($"صلاحية الرصيد يجب أن تكون بين {SettingRanges.MinExpiryDays} و{SettingRanges.MaxExpiryDays} يوم");
    }
}
