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
public sealed record Quote(
    IReadOnlyList<QuoteLine> Lines,
    long Subtotal,
    IReadOnlyList<QuoteDiscount> Discounts,
    long DiscountTotal,
    long CreditApplied,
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

/// <summary>Input of <see cref="ICartQuoteCalculator"/>.</summary>
public sealed record CartQuoteInput(Guid CustomerId, IReadOnlyList<QuoteLineInput> Lines, string? PromoCode, bool UseCredit);

/// <summary>Runs the single pricing engine for a cart (reused by checkout in P4 and group quotes in P5).</summary>
public interface ICartQuoteCalculator
{
    Task<Quote> QuoteAsync(CartQuoteInput input, CancellationToken cancellationToken);
}

/// <summary>A product and its category path (category first, then ancestors).</summary>
public sealed record ProductBadgeTarget(Guid ProductId, IReadOnlyList<Guid> CategoryPath);

/// <summary><c>promotionBadges</c> of catalogue products (06 §2.3); Pricing owns the targeting rule.</summary>
public interface IPromotionBadgeProvider
{
    /// <returns>An entry (possibly empty) for every requested product.</returns>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> GetBadgesAsync(IReadOnlyList<ProductBadgeTarget> products, DateTimeOffset now, CancellationToken cancellationToken);
}
