using Zebda.Application.Pricing.Contracts;

namespace Zebda.Application.Cart.Contracts;

/// <summary>A priced cart line (no issue) with the snapshots and line discount the order stores (05 §3.5).</summary>
public sealed record CheckoutLine(
    int Position,
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string VariantName,
    string Sku,
    Guid? ImageId,
    long UnitPrice,
    long? UnitSalePrice,
    int Quantity,
    long LineSubtotal,
    long LineDiscount);

/// <summary>
/// The locked cart priced exactly like <c>POST /cart/quote</c>: the <see cref="Quote"/> (every line, issues included),
/// the lines without an issue in cart order, and the promo code to redeem (only when its status is <c>Applied</c>).
/// </summary>
public sealed record CartCheckoutPricing(Quote Quote, IReadOnlyList<CheckoutLine> Lines, Guid? AppliedPromoCodeId, long PromoCodeAmount);

/// <summary>The cart side of checkout (04 §4.4, D-050). <see cref="PriceLockedCartAsync"/> and <see cref="ClearAsync"/> run in the <b>caller's transaction</b>.</summary>
public interface ICartCheckout
{
    /// <summary>Locks the cart row (no cart → empty quote) and prices it through the quote path.</summary>
    Task<CartCheckoutPricing> PriceLockedCartAsync(Guid customerId, string? promoCode, bool useCredit, CancellationToken cancellationToken);

    /// <summary>Removes every line of the (already locked) cart; saved with the caller's unit of work.</summary>
    Task ClearAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>
    /// The normal quote of the cart (no lock, the <c>POST /cart/quote</c> path), computed by checkout after a failed
    /// transaction was rolled back for the <c>quote</c> member of its error (06 §1.1). Not part of the transaction.
    /// </summary>
    Task<Quote> QuoteAsync(Guid customerId, string? promoCode, bool useCredit, CancellationToken cancellationToken);
}
