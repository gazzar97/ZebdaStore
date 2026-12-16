using Microsoft.Extensions.Logging;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Pricing.Contracts;

namespace Zebda.Application.Cart;

/// <summary>A cart line ready for pricing together with the Catalog snapshot it was built from.</summary>
internal sealed record PricedCartLine(QuoteLineInput Input, CatalogVariantSnapshot Snapshot);

/// <summary>
/// The single cart pricing path shared by <c>GET /cart</c>, <c>POST /cart/quote</c> and checkout: cart lines (cart order)
/// → Catalog snapshots (unknown ids skipped with a warning) → availability/issue per line → the Pricing quote.
/// </summary>
internal sealed partial class CartPricer(
    ICatalogVariantReader catalog,
    ICartQuoteCalculator calculator,
    TimeProvider timeProvider,
    ILogger<CartPricer> logger)
{
    public async Task<(PricedQuote Priced, IReadOnlyList<PricedCartLine> Lines)> PriceAsync(
        Guid customerId,
        IReadOnlyList<(Guid VariantId, int Quantity)> items,
        string? promoCode,
        bool useCredit,
        CancellationToken cancellationToken)
    {
        var snapshots = items.Count == 0
            ? new Dictionary<Guid, CatalogVariantSnapshot>()
            : (await catalog.GetSnapshotsAsync(items.Select(i => i.VariantId).ToList(), timeProvider.GetUtcNow(), cancellationToken))
                .ToDictionary(s => s.VariantId);

        var lines = new List<PricedCartLine>(items.Count);
        foreach (var (variantId, quantity) in items)
        {
            if (!snapshots.TryGetValue(variantId, out var snapshot))
            {
                LogUnknownVariant(logger, variantId);
                continue;
            }

            var (availability, issue) = CartLineEvaluator.Evaluate(quantity, snapshot);
            lines.Add(new PricedCartLine(
                new QuoteLineInput(
                    snapshot.VariantId,
                    snapshot.ProductId,
                    snapshot.ProductName,
                    snapshot.VariantName,
                    snapshot.ThumbUrl,
                    snapshot.CategoryPath,
                    snapshot.UnitPrice,
                    snapshot.ActiveSalePrice,
                    quantity,
                    lines.Count,
                    snapshot.MaxPerOrder,
                    availability,
                    issue),
                snapshot));
        }

        var code = string.IsNullOrWhiteSpace(promoCode) ? null : promoCode;
        var priced = await calculator.PriceAsync(
            new CartQuoteInput(customerId, lines.Select(l => l.Input).ToList(), code, useCredit),
            cancellationToken);
        return (priced, lines);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cart line skipped: variant {VariantId} is unknown to the catalog")]
    private static partial void LogUnknownVariant(ILogger logger, Guid variantId);
}
