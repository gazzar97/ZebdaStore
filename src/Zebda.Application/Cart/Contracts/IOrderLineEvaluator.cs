using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Application.Cart.Contracts;

public sealed record OrderLineItem(Guid VariantId, int Quantity);

/// <summary>A line with its price, availability and issue, ready for the quote.</summary>
/// <param name="Source">Index in the given list. <see cref="QuoteLineInput.Position"/> of <paramref name="Input"/> runs 0, 1, 2 … over the lines returned.</param>
public sealed record EvaluatedOrderLine(int Source, QuoteLineInput Input, CatalogVariantSnapshot Snapshot);

/// <summary>Availability of the lines of one future order, for the personal cart and for group orders.</summary>
public interface IOrderLineEvaluator
{
    /// <summary>
    /// Keeps the order; unknown variants are left out with a warning. Stock and <c>maxPerOrder</c> are compared with the total
    /// quantity of the variant over all lines, because they become one order.
    /// </summary>
    Task<IReadOnlyList<EvaluatedOrderLine>> EvaluateAsync(IReadOnlyList<OrderLineItem> items, CancellationToken cancellationToken);

    /// <summary>The checks of an added or increased line (06 §2.4); <c>null</c> = allowed.</summary>
    Error? CheckIncrease(int totalQuantity, CatalogVariantSnapshot snapshot);
}
