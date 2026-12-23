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
    string Sku,
    Guid? ImageId,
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

/// <summary>Names of products and categories in any status, and whether an image exists (admin promotion targets, campaigns).</summary>
public interface ICatalogLookup
{
    /// <returns>Known ids only.</returns>
    Task<IReadOnlyDictionary<Guid, string>> GetProductNamesAsync(IReadOnlyCollection<Guid> productIds, CancellationToken cancellationToken);

    /// <returns>Known ids only.</returns>
    Task<IReadOnlyDictionary<Guid, string>> GetCategoryNamesAsync(IReadOnlyCollection<Guid> categoryIds, CancellationToken cancellationToken);

    Task<bool> ImageExistsAsync(Guid imageId, CancellationToken cancellationToken);
}

/// <summary>Quantity of one variant to take out of stock for an order (Catalog's own twin of the Ordering contract record).</summary>
public sealed record OrderStockLine(Guid VariantId, int Quantity);

/// <summary>Stock decrement of checkout (05 §3.2 "Order movements").</summary>
public interface IOrderStock
{
    /// <summary>
    /// <b>Caller's transaction</b>: <paramref name="lines"/> are aggregated per variant and applied in ascending variant id
    /// with the conditional update (one <c>OrderPlaced</c> movement per variant, <c>reference_id</c> = <paramref name="orderId"/>).
    /// <c>false</c> on the first failure — the caller rolls back.
    /// </summary>
    Task<bool> TryDecrementAsync(Guid orderId, IReadOnlyList<OrderStockLine> lines, CancellationToken cancellationToken);
}

/// <summary>Relative image URLs for other modules' responses (order lines keep the image id snapshot, 05 §3.5).</summary>
public static class CatalogImageLinks
{
    /// <summary><c>/api/v1/images/{id}/thumb</c>, or <c>null</c>.</summary>
    public static string? Thumb(Guid? imageId) => CatalogImageUrls.For(imageId, Domain.Catalog.ImageSize.Thumb);

    /// <summary><c>/api/v1/images/{id}/large</c>, or <c>null</c>.</summary>
    public static string? Large(Guid? imageId) => CatalogImageUrls.For(imageId, Domain.Catalog.ImageSize.Large);
}
