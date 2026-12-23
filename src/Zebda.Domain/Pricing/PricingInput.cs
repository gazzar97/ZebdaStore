namespace Zebda.Domain.Pricing;

/// <summary>
/// A priced cart line (a line without a quote issue). <paramref name="Position"/> is its place in the cart (ties of the
/// proportional allocation go to the earlier position) and the key of <see cref="AppliedDiscount.LineAmounts"/>.
/// <paramref name="CategoryPath"/> is the product's category followed by all its ancestors.
/// </summary>
public sealed record PricingLine(
    int Position,
    Guid VariantId,
    Guid ProductId,
    IReadOnlyList<Guid> CategoryPath,
    long UnitPrice,
    long? UnitSalePrice,
    int Quantity)
{
    /// <summary>Step 1: <c>(sale ?? list) × quantity</c>.</summary>
    public long LineSubtotal => (UnitSalePrice ?? UnitPrice) * Quantity;
}

/// <summary>A live automatic promotion (05 §3.4). <paramref name="Value"/> is basis points or piastres.</summary>
public sealed record PromotionRule(
    Guid Id,
    string Name,
    PromotionScope Scope,
    IReadOnlyList<Guid> TargetIds,
    DiscountType DiscountType,
    long Value,
    long? MinSubtotal,
    long? MaxDiscount,
    int Priority,
    bool IsStackable);

/// <summary>A promo code that already passed its status, window, usage-limit and new-customer checks.</summary>
public sealed record PromoCodeRule(
    Guid Id,
    string Code,
    DiscountType DiscountType,
    long Value,
    long? MinSubtotal,
    long? MaxDiscount,
    bool IsStackable);

/// <summary>An instant group reward (08 §5); <c>null</c> for a personal cart.</summary>
/// <param name="OnlyPositions">
/// The lines the reward is calculated on and given to; <c>null</c> = all lines, empty = no line. A position that is not priced is ignored.
/// </param>
public sealed record GroupRewardRule(
    Guid SourceId,
    string Label,
    DiscountType ValueType,
    long Value,
    long? MaxAmount,
    bool IsStackable,
    IReadOnlyCollection<int>? OnlyPositions = null);

/// <summary>Settings <c>delivery</c> (05 §3.9).</summary>
public sealed record DeliveryRules(long FlatFee, long FreeThreshold, long MinOrder);

/// <summary>Everything <see cref="PricingEngine.Calculate"/> needs; amounts are piastres.</summary>
/// <param name="MaxDiscountBp">Setting <c>discountCap.maxPercentBp</c>.</param>
public sealed record PricingInput(
    IReadOnlyList<PricingLine> Lines,
    IReadOnlyList<PromotionRule> Promotions,
    PromoCodeRule? PromoCode,
    GroupRewardRule? GroupReward,
    long AvailableCredit,
    bool UseCredit,
    DeliveryRules Delivery,
    int MaxDiscountBp);

/// <summary>One discount after the global cap, with its allocation per line position (sums exactly to <see cref="Amount"/>).</summary>
public sealed record AppliedDiscount(
    DiscountSource Source,
    Guid SourceId,
    string Label,
    long Amount,
    IReadOnlyDictionary<int, long> LineAmounts);

/// <summary>Output of <see cref="PricingEngine.Calculate"/> (08 §7.1).</summary>
public sealed record PricingResult(
    long Subtotal,
    IReadOnlyList<AppliedDiscount> Discounts,
    long DiscountTotal,
    long CreditApplied,
    long DeliveryFee,
    long FreeDeliveryRemaining,
    long Total,
    bool MeetsMinimumOrder,
    PromoCodeOutcome PromoCodeOutcome);
