namespace Zebda.Domain.Catalog;

/// <summary>Customer-visible stock status of a variant (docs/06 §2.3); exact quantities are never exposed.</summary>
public enum StockStatus
{
    Available,
    LowStock,
    OutOfStock,
}

public static class StockStatusRules
{
    /// <summary><c>0</c> → <c>OutOfStock</c>; <c>1…threshold</c> → <c>LowStock</c>; above → <c>Available</c>.</summary>
    public static StockStatus Of(int stockQty, int lowStockThreshold) =>
        stockQty <= 0 ? StockStatus.OutOfStock
        : stockQty <= lowStockThreshold ? StockStatus.LowStock
        : StockStatus.Available;

    /// <summary>Higher is better: <c>Available</c> &gt; <c>LowStock</c> &gt; <c>OutOfStock</c>.</summary>
    public static int Rank(this StockStatus status) => status switch
    {
        StockStatus.Available => 2,
        StockStatus.LowStock => 1,
        _ => 0,
    };
}

public static class ProductAvailability
{
    /// <summary>The best status among the active variants' statuses, or <c>null</c> without any.</summary>
    public static StockStatus? Best(IEnumerable<StockStatus> statuses)
    {
        ArgumentNullException.ThrowIfNull(statuses);

        StockStatus? best = null;
        foreach (var status in statuses)
        {
            if (best is null || status.Rank() > best.Value.Rank())
            {
                best = status;
            }
        }

        return best;
    }
}
