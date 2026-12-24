using Microsoft.Extensions.Logging;
using Zebda.Application.Cart.Contracts;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Cart;
using Zebda.Domain.Common;

namespace Zebda.Application.Cart;

/// <summary><see cref="IOrderLineEvaluator"/>: the same code for the personal cart and for group orders.</summary>
internal sealed partial class OrderLineEvaluator(ICatalogVariantReader catalog, TimeProvider timeProvider, ILogger<OrderLineEvaluator> logger) : IOrderLineEvaluator
{
    public Task<IReadOnlyList<EvaluatedOrderLine>> EvaluateAsync(IReadOnlyList<OrderLineItem> items, CancellationToken cancellationToken) =>
        EvaluateAsync(catalog, items, timeProvider.GetUtcNow(), logger, cancellationToken);

    public Error? CheckIncrease(int totalQuantity, CatalogVariantSnapshot snapshot) => Check(totalQuantity, snapshot);

    internal static async Task<IReadOnlyList<EvaluatedOrderLine>> EvaluateAsync(
        ICatalogVariantReader catalog, IReadOnlyList<OrderLineItem> items, DateTimeOffset now, ILogger logger, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count == 0)
        {
            return [];
        }

        var totals = items.GroupBy(i => i.VariantId).ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));
        var snapshots = (await catalog.GetSnapshotsAsync(totals.Keys, now, cancellationToken)).ToDictionary(s => s.VariantId);

        var lines = new List<EvaluatedOrderLine>(items.Count);
        for (var source = 0; source < items.Count; source++)
        {
            var (variantId, quantity) = items[source];
            if (!snapshots.TryGetValue(variantId, out var snapshot))
            {
                LogUnknownVariant(logger, variantId);
                continue;
            }

            var (availability, issue) = CartLineEvaluator.Evaluate(totals[variantId], snapshot);
            lines.Add(new EvaluatedOrderLine(
                source,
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

        return lines;
    }

    /// <summary>In 06 §2.4 order; <c>null</c> when allowed.</summary>
    internal static Error? Check(int totalQuantity, CatalogVariantSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!snapshot.IsOrderable)
        {
            return CartErrors.ItemUnavailable;
        }

        if (snapshot.MaxPerOrder is { } max && totalQuantity > max)
        {
            return CartErrors.MaxPerOrderExceeded;
        }

        return totalQuantity > snapshot.StockQty ? CartErrors.ItemOutOfStock : null;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cart line skipped: variant {VariantId} is unknown to the catalog")]
    private static partial void LogUnknownVariant(ILogger logger, Guid variantId);
}
