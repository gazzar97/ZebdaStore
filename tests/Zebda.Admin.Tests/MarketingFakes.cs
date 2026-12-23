using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>Promotion, promo-code and settings DTO builders for the Admin component tests.</summary>
internal static class MarketingFakes
{
    public static readonly DateTimeOffset Start = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    public static PromotionResponse Promotion(
        string name = "خصم الألبان",
        MarketingStatus status = MarketingStatus.Draft,
        PromotionScope scope = PromotionScope.Cart,
        bool live = false,
        params PromotionTarget[] targets) => new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Scope = scope,
            Targets = targets,
            DiscountType = DiscountType.Percent,
            Value = 1250,
            MaxDiscount = 5000,
            StartsAt = Start,
            Priority = 3,
            IsStackable = true,
            Status = status,
            IsLive = live,
            CreatedAt = Start,
        };

    public static PromoCodeResponse Code(
        string code = "SAVE10",
        MarketingStatus status = MarketingStatus.Draft,
        int? limit = 500,
        int redeemed = 12) => new()
        {
            Id = Guid.NewGuid(),
            Code = code,
            DiscountType = DiscountType.Fixed,
            Value = 2500,
            MinSubtotal = 20000,
            UsageLimitTotal = limit,
            UsageLimitPerCustomer = 1,
            TimesRedeemed = redeemed,
            StartsAt = Start,
            IsStackable = false,
            Status = status,
            CreatedAt = Start,
        };

    public static PagedResponseOfPromotionResponse Page(params PromotionResponse[] rows) =>
        new() { Items = rows, Page = 1, PageSize = 20, TotalCount = rows.Length };

    public static PagedResponseOfPromoCodeResponse Page(params PromoCodeResponse[] rows) =>
        new() { Items = rows, Page = 1, PageSize = 20, TotalCount = rows.Length };

    public static AdminSettingsResponse Settings(DateTimeOffset? deliveryChanged = null) => new()
    {
        Delivery = new DeliverySettingsResponse { FlatFee = 2500, FreeThreshold = 50000, MinOrder = 15000, Version = deliveryChanged is null ? "0" : "17", UpdatedAt = deliveryChanged },
        DiscountCap = new DiscountCapSettingsResponse { MaxPercentBp = 3000, Version = "0" },
        Otp = new OtpSettingsResponse { TtlSeconds = 300, MaxAttempts = 5, ResendSeconds = 60, MaxPerHour = 5, Version = "0" },
        Rewards = new RewardsSettingsResponse { DefaultExpiryDays = 90, Version = "0" },
    };
}
