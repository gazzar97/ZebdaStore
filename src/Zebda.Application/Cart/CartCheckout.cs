using Zebda.Application.Cart.Contracts;
using Zebda.Application.Pricing.Contracts;

namespace Zebda.Application.Cart;

/// <summary>
/// <see cref="ICartCheckout"/>: locks the cart row (<c>GetForUpdateAsync</c>) and prices its lines through
/// <see cref="CartPricer"/>, the same path as the quote endpoints. Runs in the caller's transaction (04 §4.2).
/// </summary>
internal sealed class CartCheckout(ICartRepository carts, CartPricer pricer, TimeProvider timeProvider) : ICartCheckout
{
    public async Task<Quote> QuoteAsync(Guid customerId, string? promoCode, bool useCredit, CancellationToken cancellationToken)
    {
        var items = await carts.GetItemsAsync(customerId, cancellationToken);
        var (priced, _) = await pricer.PriceAsync(customerId, items.Select(i => (i.VariantId, i.Quantity)).ToList(), promoCode, useCredit, cancellationToken);
        return priced.Quote;
    }

    public async Task<CartCheckoutPricing> PriceLockedCartAsync(Guid customerId, string? promoCode, bool useCredit, CancellationToken cancellationToken)
    {
        var cart = await carts.GetForUpdateAsync(customerId, cancellationToken);
        var items = cart is null
            ? []
            : cart.Items.OrderBy(i => i.AddedAt).ThenBy(i => i.VariantId).Select(i => (i.VariantId, i.Quantity)).ToList();

        var (priced, lines) = await pricer.PriceAsync(customerId, items, promoCode, useCredit, cancellationToken);
        var checkoutLines = lines
            .Where(l => l.Input.Issue is null)
            .Select(l => new CheckoutLine(
                l.Input.Position,
                l.Snapshot.VariantId,
                l.Snapshot.ProductId,
                l.Snapshot.ProductName,
                l.Snapshot.VariantName,
                l.Snapshot.Sku,
                l.Snapshot.ImageId,
                l.Input.UnitPrice,
                l.Input.UnitSalePrice,
                l.Input.Quantity,
                (l.Input.UnitSalePrice ?? l.Input.UnitPrice) * l.Input.Quantity,
                priced.LineDiscountsByVariant.GetValueOrDefault(l.Snapshot.VariantId)))
            .ToList();
        return new CartCheckoutPricing(priced.Quote, checkoutLines, priced.AppliedPromoCodeId, priced.PromoCodeAmount);
    }

    public async Task ClearAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var cart = await carts.GetForUpdateAsync(customerId, cancellationToken);
        cart?.Clear(timeProvider.GetUtcNow());
    }
}
