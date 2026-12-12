using Zebda.Domain.Common;

namespace Zebda.Domain.Catalog;

/// <summary>
/// A sellable pack of a product (<c>catalog.product_variants</c>, auditable). Every admin edit increments
/// <see cref="Version"/> (the admin <c>ETag</c>, D-041). <see cref="StockQty"/> is read-only here: stock changes only
/// through the conditional SQL update of the stock ledger, never through a tracked entity.
/// </summary>
public sealed class ProductVariant : Entity, IAuditable
{
    public const int MaxNameLength = 50;
    public const long MaxPrice = 100_000_000;
    public const int MaxLowStockThreshold = 100_000;
    public const int MaxPerOrderLimit = 999;
    public const int DefaultLowStockThreshold = 5;

    private ProductVariant()
    {
    }

    public Guid ProductId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>Upper-case SKU (<see cref="Catalog.Sku"/>).</summary>
    public string Sku { get; private set; } = string.Empty;

    /// <summary>List price in piastres.</summary>
    public long Price { get; private set; }

    public long? SalePrice { get; private set; }

    public DateTimeOffset? SaleStartsAt { get; private set; }

    public DateTimeOffset? SaleEndsAt { get; private set; }

    /// <summary>Set only by the persistence read path (the stock ledger owns every change).</summary>
    public int StockQty { get; private set; }

    public int LowStockThreshold { get; private set; }

    public int? MaxPerOrder { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Admin concurrency token; incremented by every admin edit, never by stock changes.</summary>
    public int Version { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public StockStatus StockStatus => StockStatusRules.Of(StockQty, LowStockThreshold);

    /// <summary>A new active variant with stock 0 and version 0; <paramref name="sku"/> must be valid (<see cref="Catalog.Sku"/>).</summary>
    public static Result<ProductVariant> Create(
        Guid productId,
        string name,
        string sku,
        long price,
        long? salePrice,
        DateTimeOffset? saleStartsAt,
        DateTimeOffset? saleEndsAt,
        int lowStockThreshold,
        int? maxPerOrder,
        int sortOrder,
        DateTimeOffset now)
    {
        var normalizedSku = Catalog.Sku.Normalize(sku);
        if (normalizedSku is null)
        {
            return CatalogErrors.Field("sku", "رمز SKU غير صحيح");
        }

        var pricing = PriceRules.Validate(price, salePrice, saleStartsAt, saleEndsAt);
        if (pricing is not null)
        {
            return pricing;
        }

        return new ProductVariant
        {
            ProductId = productId,
            Name = name.Trim(),
            Sku = normalizedSku,
            Price = price,
            SalePrice = salePrice,
            SaleStartsAt = saleStartsAt,
            SaleEndsAt = saleEndsAt,
            StockQty = 0,
            LowStockThreshold = lowStockThreshold,
            MaxPerOrder = maxPerOrder,
            SortOrder = sortOrder,
            IsActive = true,
            Version = 0,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>Name, SKU, low-stock threshold, max per order and sort order (needs <c>catalog.write</c>).</summary>
    public Result Update(string name, string sku, int lowStockThreshold, int? maxPerOrder, int sortOrder, DateTimeOffset now)
    {
        var normalizedSku = Catalog.Sku.Normalize(sku);
        if (normalizedSku is null)
        {
            return CatalogErrors.Field("sku", "رمز SKU غير صحيح");
        }

        Name = name.Trim();
        Sku = normalizedSku;
        LowStockThreshold = lowStockThreshold;
        MaxPerOrder = maxPerOrder;
        SortOrder = sortOrder;
        Touch(now);
        return Result.Success();
    }

    /// <summary>Price and sale schedule (needs <c>catalog.pricing</c>).</summary>
    public Result SetPrice(long price, long? salePrice, DateTimeOffset? saleStartsAt, DateTimeOffset? saleEndsAt, DateTimeOffset now)
    {
        var pricing = PriceRules.Validate(price, salePrice, saleStartsAt, saleEndsAt);
        if (pricing is not null)
        {
            return pricing;
        }

        Price = price;
        SalePrice = salePrice;
        SaleStartsAt = saleStartsAt;
        SaleEndsAt = saleEndsAt;
        Touch(now);
        return Result.Success();
    }

    /// <returns><c>true</c> when the state changed (and the version was incremented).</returns>
    public bool Activate(DateTimeOffset now) => SetActive(true, now);

    /// <returns><c>true</c> when the state changed (and the version was incremented).</returns>
    public bool Deactivate(DateTimeOffset now) => SetActive(false, now);

    /// <summary>PRC-02: a sale price is set and <c>starts ≤ now &lt; ends</c> (open bounds when null).</summary>
    public bool IsSaleActive(DateTimeOffset now) =>
        SalePrice is not null
        && (SaleStartsAt is null || SaleStartsAt <= now)
        && (SaleEndsAt is null || now < SaleEndsAt);

    /// <summary>The sale price while the sale is active, else <c>null</c>.</summary>
    public long? ActiveSalePrice(DateTimeOffset now) => IsSaleActive(now) ? SalePrice : null;

    /// <summary>The price the customer pays now (sale-aware).</summary>
    public long EffectivePrice(DateTimeOffset now) => ActiveSalePrice(now) ?? Price;

    private bool SetActive(bool active, DateTimeOffset now)
    {
        if (IsActive == active)
        {
            return false;
        }

        IsActive = active;
        Touch(now);
        return true;
    }

    private void Touch(DateTimeOffset now)
    {
        Version++;
        UpdatedAt = now;
    }
}

/// <summary>Price rules of docs/06 §3.2 as field errors.</summary>
public static class PriceRules
{
    /// <summary>The first broken rule (<c>price</c>, <c>salePrice</c>, <c>saleStartsAt</c>, <c>saleEndsAt</c>), or <c>null</c>.</summary>
    public static Error? Validate(long price, long? salePrice, DateTimeOffset? saleStartsAt, DateTimeOffset? saleEndsAt)
    {
        if (price is < 1 or > ProductVariant.MaxPrice)
        {
            return CatalogErrors.Field("price", "السعر يجب أن يكون أكبر من صفر ولا يزيد عن 1,000,000 جنيه");
        }

        if (salePrice is { } sale && (sale < 1 || sale >= price))
        {
            return CatalogErrors.Field("salePrice", "سعر العرض يجب أن يكون أقل من السعر الأصلي وأكبر من صفر");
        }

        if (salePrice is null && saleStartsAt is not null)
        {
            return CatalogErrors.Field("saleStartsAt", "لا يمكن تحديد بداية العرض بدون سعر عرض");
        }

        if (salePrice is null && saleEndsAt is not null)
        {
            return CatalogErrors.Field("saleEndsAt", "لا يمكن تحديد نهاية العرض بدون سعر عرض");
        }

        if (saleStartsAt is { } starts && saleEndsAt is { } ends && starts >= ends)
        {
            return CatalogErrors.Field("saleEndsAt", "نهاية العرض يجب أن تكون بعد بدايته");
        }

        return null;
    }
}

/// <summary>The card variant of a product (docs/06 §2.3).</summary>
public static class CardVariant
{
    /// <summary>
    /// Among the active variants that are not out of stock (or all active variants when every one is), the lowest
    /// effective price; ties → lowest sort order, then id. <c>null</c> without an active variant.
    /// </summary>
    public static ProductVariant? Select(IEnumerable<ProductVariant> variants, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(variants);

        var active = variants.Where(v => v.IsActive).ToList();
        var candidates = active.Where(v => v.StockStatus != StockStatus.OutOfStock).ToList();
        if (candidates.Count == 0)
        {
            candidates = active;
        }

        return candidates
            .OrderBy(v => v.EffectivePrice(now))
            .ThenBy(v => v.SortOrder)
            .ThenBy(v => v.Id)
            .FirstOrDefault();
    }
}
