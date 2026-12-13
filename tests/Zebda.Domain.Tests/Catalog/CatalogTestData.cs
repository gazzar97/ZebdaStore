using System.Reflection;
using Zebda.Domain.Catalog;

namespace Zebda.Domain.Tests.Catalog;

internal static class CatalogTestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static readonly PropertyInfo StockQtyProperty = typeof(ProductVariant).GetProperty(nameof(ProductVariant.StockQty))!;

    public static ProductVariant Variant(
        long price = 4500,
        long? salePrice = null,
        DateTimeOffset? startsAt = null,
        DateTimeOffset? endsAt = null,
        int stock = 10,
        int threshold = 5,
        int sortOrder = 0,
        bool active = true,
        string sku = "SKU-1")
    {
        var variant = ProductVariant.Create(Guid.CreateVersion7(), "٥٠٠ جم", sku, price, salePrice, startsAt, endsAt, threshold, null, sortOrder, Now).Value;
        if (!active)
        {
            variant.Deactivate(Now);
        }

        // Stock is set only by the persistence read path (the ledger owns changes); simulate a loaded row.
        StockQtyProperty.SetValue(variant, stock);
        return variant;
    }
}
