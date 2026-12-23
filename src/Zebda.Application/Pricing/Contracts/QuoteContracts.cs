namespace Zebda.Application.Pricing.Contracts;

/// <summary>Availability of a quote line (06 §1.2).</summary>
public enum LineAvailability
{
    Available,
    LowStock,
    InsufficientStock,
    OutOfStock,
    Unavailable,
}

/// <summary>Source of a quote discount (06 §1.2; <c>GroupReward</c> is used from P5).</summary>
public enum DiscountSource
{
    Promotion,
    PromoCode,
    GroupReward,
}

/// <summary>Outcome of the promo code in a quote (06 §1.2).</summary>
public enum QuotePromoCodeStatus
{
    Applied,
    Invalid,
    NotApplicable,
    LimitReached,
    NotCombinable,
}

/// <summary>A problem that excludes the line from every amount and blocks checkout; <see cref="Message"/> is Arabic.</summary>
public sealed record QuoteLineIssue(string Code, string Message);

/// <summary>One cart line of a <see cref="Quote"/>; no stock quantity is ever exposed (D-039).</summary>
public sealed record QuoteLine(
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string VariantName,
    string? ImageUrl,
    int Quantity,
    long UnitPrice,
    long? UnitSalePrice,
    long LineSubtotal,
    LineAvailability Availability,
    int? MaxPerOrder,
    QuoteLineIssue? Issue);

/// <summary>One applied discount after the global cap.</summary>
public sealed record QuoteDiscount(DiscountSource Source, Guid? SourceId, string Label, long Amount);

/// <summary>The promo code of the request, normalised, with its outcome and an Arabic message.</summary>
public sealed record QuotePromoCode(string Code, QuotePromoCodeStatus Status, string Message);

/// <summary>The authoritative quote (06 §1.2, P3 shape — D-043). Amounts are piastres.</summary>
/// <param name="CreditApplied">Reward credit used in this quote.</param>
/// <param name="CreditAvailable">Reward credit the customer could spend now, also when the quote does not use it.</param>
public sealed record Quote(
    IReadOnlyList<QuoteLine> Lines,
    long Subtotal,
    IReadOnlyList<QuoteDiscount> Discounts,
    long DiscountTotal,
    long CreditApplied,
    long CreditAvailable,
    long DeliveryFee,
    long FreeDeliveryThreshold,
    long FreeDeliveryRemaining,
    long Total,
    long MinimumOrder,
    bool MeetsMinimumOrder,
    bool CanCheckout,
    QuotePromoCode? PromoCode);

/// <summary>
/// A cart line prepared by the Cart module: the Catalog snapshot fields, the line's place in the cart, its availability
/// and its issue (<c>null</c> = the line is priced).
/// </summary>
public sealed record QuoteLineInput(
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string VariantName,
    string? ImageUrl,
    IReadOnlyList<Guid> CategoryPath,
    long UnitPrice,
    long? UnitSalePrice,
    int Quantity,
    int Position,
    int? MaxPerOrder,
    LineAvailability Availability,
    QuoteLineIssue? Issue);

/// <summary>What the value of a <see cref="QuoteGroupReward"/> is; the same names as the domain's <c>DiscountType</c>.</summary>
public enum GroupRewardValueType
{
    Percent,
    Fixed,
}

/// <summary>An instant group reward, already decided by the caller; the quote only calculates its amount (08 §5).</summary>
/// <param name="SourceId">The campaign (05 <c>order_discounts</c>).</param>
/// <param name="Value">Basis points or piastres.</param>
/// <param name="OnlyPositions">Positions of <see cref="CartQuoteInput.Lines"/>; <c>null</c> = all lines, empty = no line.</param>
public sealed record QuoteGroupReward(
    Guid SourceId,
    string Label,
    GroupRewardValueType ValueType,
    long Value,
    long MaxAmount,
    bool IsStackable,
    IReadOnlyCollection<int>? OnlyPositions);

/// <summary>Input of <see cref="ICartQuoteCalculator"/>.</summary>
/// <param name="GroupReward"><c>null</c> for a personal cart.</param>
public sealed record CartQuoteInput(
    Guid CustomerId,
    IReadOnlyList<QuoteLineInput> Lines,
    string? PromoCode,
    bool UseCredit,
    QuoteGroupReward? GroupReward = null);

/// <summary>
/// The quote plus what checkout needs to persist it: the engine's line allocations (08 §7.1), and the promo code id and amount when
/// <c>promoCode.status = Applied</c>.
/// </summary>
/// <param name="LineDiscounts">
/// Line position → sum of all discounts on that line; lines without a discount are absent. By position and not by variant, because in
/// a group two people can have the same variant.
/// </param>
public sealed record PricedQuote(Quote Quote, IReadOnlyDictionary<int, long> LineDiscounts, Guid? AppliedPromoCodeId, long PromoCodeAmount);

/// <summary>Runs the single pricing engine for a cart (used by the cart quote and checkout; group quotes in P5).</summary>
public interface ICartQuoteCalculator
{
    Task<PricedQuote> PriceAsync(CartQuoteInput input, CancellationToken cancellationToken);
}

/// <summary>Promo-code redemption by checkout (05 §3.4).</summary>
public interface IPromoCodeRedemptions
{
    /// <summary>
    /// <b>Caller's transaction</b>: the conditional <c>times_redeemed + 1</c> update (live code, total limit not reached) and one
    /// <c>Applied</c> redemption row. <c>false</c> when the update matched no row (<c>pricing.promo_limit_reached</c>).
    /// </summary>
    Task<bool> TryRedeemAsync(Guid promoCodeId, Guid customerId, Guid orderId, long amount, DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>A product and its category path (category first, then ancestors).</summary>
public sealed record ProductBadgeTarget(Guid ProductId, IReadOnlyList<Guid> CategoryPath);

/// <summary><c>promotionBadges</c> of catalogue products (06 §2.3); Pricing owns the targeting rule.</summary>
public interface IPromotionBadgeProvider
{
    /// <returns>An entry (possibly empty) for every requested product.</returns>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> GetBadgesAsync(IReadOnlyList<ProductBadgeTarget> products, DateTimeOffset now, CancellationToken cancellationToken);
}
