namespace Zebda.Application.Catalog.Contracts;

/// <summary>Stock status of a variant as seen by other modules (06 §2.3).</summary>
public enum CatalogStockStatus
{
    Available,
    LowStock,
    OutOfStock,
}

/// <summary>
/// What other modules may know about a variant at <c>now</c>. <see cref="ActiveSalePrice"/> is resolved by Catalog
/// (<c>ProductVariant.ActiveSalePrice</c>); <see cref="IsOrderable"/> = variant active and product visible (05 §3.2);
/// <see cref="CategoryPath"/> = the product's category id first, then its ancestors. <see cref="StockQty"/> is for
/// server-side checks only and is never returned to customers (D-039).
/// </summary>
public sealed record CatalogVariantSnapshot(
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string VariantName,
    string? ThumbUrl,
    long UnitPrice,
    long? ActiveSalePrice,
    int StockQty,
    CatalogStockStatus StockStatus,
    int? MaxPerOrder,
    bool IsOrderable,
    IReadOnlyList<Guid> CategoryPath);

/// <summary>Variant snapshots for the cart and the quote (one query for all ids).</summary>
public interface ICatalogVariantReader
{
    /// <returns>One snapshot per known id; unknown ids are absent.</returns>
    Task<IReadOnlyList<CatalogVariantSnapshot>> GetSnapshotsAsync(IReadOnlyCollection<Guid> variantIds, DateTimeOffset now, CancellationToken cancellationToken);
}

/// <summary>Names of products and categories in any status (admin promotion targets).</summary>
public interface ICatalogLookup
{
    /// <returns>Known ids only.</returns>
    Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);

    /// <returns>Known ids only.</returns>
    Task<IReadOnlyDictionary<Guid, string>> GetCategoryNamesAsync(IReadOnlyCollection<Guid> categoryIds, CancellationToken cancellationToken);
}
