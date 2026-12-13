using System.Globalization;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Cart;

namespace Zebda.Application.Cart;

/// <summary>
/// Availability and issue of a cart line (06 §1.2). Issue priority: <c>Unavailable</c> &gt; stock (<c>OutOfStock</c>,
/// <c>InsufficientStock</c>) &gt; <c>max_per_order</c>. Messages are Arabic and never reveal a stock quantity.
/// </summary>
public static class CartLineEvaluator
{
    public const string UnavailableMessage = "هذا المنتج غير متاح حالياً، احذفه من السلة";
    public const string OutOfStockMessage = "نفدت الكمية من هذا المنتج حالياً، احذفه من السلة";
    public const string InsufficientStockMessage = "الكمية المطلوبة غير متوفرة حالياً، قلّل الكمية";

    public static string MaxPerOrderMessage(int maxPerOrder) =>
        string.Create(CultureInfo.InvariantCulture, $"الكمية أكبر من الحد المسموح لهذا المنتج ({maxPerOrder})");

    public static (LineAvailability Availability, QuoteLineIssue? Issue) Evaluate(int quantity, CatalogVariantSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (!snapshot.IsOrderable)
        {
            return (LineAvailability.Unavailable, new QuoteLineIssue(CartErrors.ItemUnavailable.Code, UnavailableMessage));
        }

        if (snapshot.StockQty <= 0)
        {
            return (LineAvailability.OutOfStock, new QuoteLineIssue(CartErrors.ItemOutOfStock.Code, OutOfStockMessage));
        }

        if (snapshot.StockQty < quantity)
        {
            return (LineAvailability.InsufficientStock, new QuoteLineIssue(CartErrors.ItemOutOfStock.Code, InsufficientStockMessage));
        }

        var availability = snapshot.StockStatus == CatalogStockStatus.LowStock ? LineAvailability.LowStock : LineAvailability.Available;
        return snapshot.MaxPerOrder is { } max && quantity > max
            ? (availability, new QuoteLineIssue(CartErrors.MaxPerOrderExceeded.Code, MaxPerOrderMessage(max)))
            : (availability, null);
    }
}
