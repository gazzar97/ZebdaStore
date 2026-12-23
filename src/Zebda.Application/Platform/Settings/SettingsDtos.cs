namespace Zebda.Application.Platform.Settings;

/// <summary>Setting keys of <c>platform.app_settings</c> (05 §3.9).</summary>
public static class SettingKeys
{
    public const string Delivery = "delivery";
    public const string DiscountCap = "discountCap";
    public const string Otp = "otp";
    public const string Rewards = "rewards";

    public static IReadOnlyList<string> All { get; } = [Delivery, DiscountCap, Otp, Rewards];
}

/// <summary>A section of <c>GET /admin/settings</c>; <c>version</c> is its <c>ETag</c> value (<c>"0"</c> = no row yet).</summary>
public sealed record DeliverySettingsResponse(long FlatFee, long FreeThreshold, long MinOrder, string Version, DateTime? UpdatedAt);

public sealed record DiscountCapSettingsResponse(int MaxPercentBp, string Version, DateTime? UpdatedAt);

public sealed record OtpSettingsResponse(int TtlSeconds, int MaxAttempts, int ResendSeconds, int MaxPerHour, string Version, DateTime? UpdatedAt);

public sealed record RewardsSettingsResponse(int DefaultExpiryDays, string Version, DateTime? UpdatedAt);

/// <summary><c>GET /admin/settings</c>.</summary>
public sealed record AdminSettingsResponse(
    DeliverySettingsResponse Delivery,
    DiscountCapSettingsResponse DiscountCap,
    OtpSettingsResponse Otp,
    RewardsSettingsResponse Rewards);

/// <summary><c>PUT /admin/settings/delivery</c> (piastres).</summary>
public sealed record DeliverySettingsRequest(long FlatFee, long FreeThreshold, long MinOrder);

/// <summary><c>PUT /admin/settings/discount-cap</c> (basis points).</summary>
public sealed record DiscountCapSettingsRequest(int MaxPercentBp);

/// <summary><c>PUT /admin/settings/otp</c>.</summary>
public sealed record OtpSettingsRequest(int TtlSeconds, int MaxAttempts, int ResendSeconds, int MaxPerHour);

/// <summary><c>PUT /admin/settings/rewards</c>.</summary>
public sealed record RewardsSettingsRequest(int DefaultExpiryDays);

public sealed record AdminGetSettingsQuery;

/// <summary>A typed <c>PUT</c> of one section with the <c>If-Match</c> version.</summary>
public sealed record UpdateSettingCommand<TRequest>(uint ExpectedVersion, TRequest Request);

/// <summary>A stored section: its JSON value, row version (<c>xmin</c>) and last change.</summary>
public sealed record StoredSetting(string Json, uint Version, DateTimeOffset UpdatedAt);

/// <summary>Admin read/write port of <c>platform.app_settings</c>.</summary>
public interface ISettingsStore
{
    Task<StoredSetting?> GetAsync(string key, CancellationToken cancellationToken);

    /// <summary>
    /// Inserts (<paramref name="expectedVersion"/> 0) or updates the row with that version; a lost race or a stale
    /// version gives <c>null</c> (412).
    /// </summary>
    Task<StoredSetting?> SaveAsync(string key, string json, uint expectedVersion, Guid adminUserId, CancellationToken cancellationToken);
}
