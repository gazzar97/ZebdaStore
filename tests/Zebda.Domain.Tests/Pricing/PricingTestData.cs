using Zebda.Domain.Pricing;

namespace Zebda.Domain.Tests.Pricing;

/// <summary>Builders for <see cref="PricingEngine"/> inputs (defaults: flat 2500 / free 50 000 / min 15 000 / cap 3000 bp).</summary>
internal static class PricingTestData
{
    public static readonly DeliveryRules DefaultDelivery = new(FlatFee: 2500, FreeThreshold: 50_000, MinOrder: 15_000);

    public const int DefaultCapBp = 3000;

    public static readonly Guid Dairy = new("0193b000-0000-7000-8000-00000000da11");

    public static readonly Guid Other = new("0193b000-0000-7000-8000-0000000000e1");

    public static PricingLine Line(
        int position,
        long unitPrice,
        int quantity = 1,
        long? salePrice = null,
        Guid? productId = null,
        params Guid[] categoryPath) =>
        new(
            position,
            Guid.CreateVersion7(),
            productId ?? Guid.CreateVersion7(),
            categoryPath.Length == 0 ? [Other] : categoryPath,
            unitPrice,
            salePrice,
            quantity);

    public static PromotionRule Promotion(
        PromotionScope scope,
        DiscountType type,
        long value,
        bool stackable = true,
        int priority = 10,
        long? minSubtotal = null,
        long? maxDiscount = null,
        string name = "عرض",
        Guid? id = null,
        params Guid[] targets) =>
        new(id ?? Guid.CreateVersion7(), name, scope, targets, type, value, minSubtotal, maxDiscount, priority, stackable);

    public static PromoCodeRule Code(DiscountType type, long value, bool stackable = true, long? minSubtotal = null, long? maxDiscount = null, string code = "ZEBDA10") =>
        new(Guid.CreateVersion7(), code, type, value, minSubtotal, maxDiscount, stackable);

    public static GroupRewardRule Group(DiscountType type, long value, bool stackable = true, long? maxAmount = null) =>
        new(Guid.CreateVersion7(), "مكافأة الطلب الجماعي", type, value, maxAmount, stackable);

    public static PricingInput Input(
        IReadOnlyList<PricingLine> lines,
        IReadOnlyList<PromotionRule>? promotions = null,
        PromoCodeRule? code = null,
        GroupRewardRule? group = null,
        long credit = 0,
        bool useCredit = false,
        DeliveryRules? delivery = null,
        int capBp = DefaultCapBp) =>
        new(lines, promotions ?? [], code, group, credit, useCredit, delivery ?? DefaultDelivery, capBp);
}
