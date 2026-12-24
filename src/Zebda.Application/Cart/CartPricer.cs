using Microsoft.Extensions.Logging;
using Zebda.Application.Cart.Contracts;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Pricing.Contracts;

namespace Zebda.Application.Cart;

/// <summary>
/// The single cart pricing path shared by <c>GET /cart</c>, <c>POST /cart/quote</c> and checkout: cart lines (cart order)
/// → <see cref="OrderLineEvaluator"/> (snapshot, availability and issue per line) → the Pricing quote.
/// </summary>
internal sealed class CartPricer(
    ICatalogVariantReader catalog,
    ICartQuoteCalculator calculator,
    TimeProvider timeProvider,
    ILogger<CartPricer> logger)
{
    public async Task<(PricedQuote Priced, IReadOnlyList<EvaluatedOrderLine> Lines)> PriceAsync(
        Guid customerId,
        IReadOnlyList<(Guid VariantId, int Quantity)> items,
        string? promoCode,
        bool useCredit,
        CancellationToken cancellationToken)
    {
        var lines = await OrderLineEvaluator.EvaluateAsync(
            catalog, items.Select(i => new OrderLineItem(i.VariantId, i.Quantity)).ToList(), timeProvider.GetUtcNow(), logger, cancellationToken);

        var code = string.IsNullOrWhiteSpace(promoCode) ? null : promoCode;
        var priced = await calculator.PriceAsync(
            new CartQuoteInput(customerId, lines.Select(l => l.Input).ToList(), code, useCredit),
            cancellationToken);
        return (priced, lines);
    }
}
