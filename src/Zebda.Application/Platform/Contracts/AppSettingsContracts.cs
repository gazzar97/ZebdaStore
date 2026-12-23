namespace Zebda.Application.Platform.Contracts;

/// <summary>Setting <c>delivery</c> (05 §3.9): flat fee, free-delivery threshold and minimum order, in piastres.</summary>
public sealed record DeliverySettings(long FlatFee, long FreeThreshold, long MinOrder)
{
    public static DeliverySettings Default { get; } = new(2500, 50_000, 15_000);
}

/// <summary>Setting <c>discountCap</c>: maximum total discount in basis points of the subtotal.</summary>
public sealed record DiscountCapSettings(int MaxPercentBp)
{
    public static DiscountCapSettings Default { get; } = new(3000);
}

/// <summary>Setting <c>otp</c>; its default is the <c>Identity:Otp</c> configuration.</summary>
public sealed record OtpSettings(int TtlSeconds, int MaxAttempts, int ResendSeconds, int MaxPerHour);

/// <summary>Setting <c>rewards</c>: after how many days credit added by an admin expires (D-065). Applies to later additions only.</summary>
public sealed record RewardsSettings(int DefaultExpiryDays)
{
    public static RewardsSettings Default { get; } = new(90);
}

/// <summary>
/// Effective application settings of <c>platform.app_settings</c> (D-046): the stored row, or the default when there
/// is none. No cache — one primary-key read per call.
/// </summary>
public interface IAppSettings
{
    Task<DeliverySettings> GetDeliveryAsync(CancellationToken cancellationToken);

    Task<DiscountCapSettings> GetDiscountCapAsync(CancellationToken cancellationToken);

    Task<OtpSettings> GetOtpAsync(CancellationToken cancellationToken);

    Task<RewardsSettings> GetRewardsAsync(CancellationToken cancellationToken);
}

/// <summary>Supplies the default <c>otp</c> setting (implemented by Identity from its <c>Identity:Otp</c> options).</summary>
public interface IOtpSettingsDefaults
{
    OtpSettings Defaults { get; }
}
