using Zebda.Application.Catalog.Admin;
using Zebda.Application.Common;
using Zebda.Domain.Catalog;

namespace Zebda.Application.Catalog.Abstractions;

/// <summary>Database constraint names the catalog handlers map to business errors.</summary>
public static class CatalogConstraints
{
    public const string CategorySlug = "ux_categories_slug";
    public const string VariantSku = "ux_product_variants_sku";
    public const string ImageSha256 = "ux_images_sha256";
    public const string StockMovementKey = "ux_stock_movements_idempotency_key";
}

/// <summary>One node of the category hierarchy (for <see cref="CategoryTree"/>).</summary>
public sealed record CategoryNode(Guid Id, Guid? ParentId);

public interface ICategoryRepository
{
    void Add(Category category);

    Task<Category?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Every category as <c>(id, parentId)</c>.</summary>
    Task<IReadOnlyList<CategoryNode>> GetTreeNodesAsync(CancellationToken cancellationToken);

    /// <summary>Direct children of <paramref name="parentId"/> (<c>null</c> = roots), tracked.</summary>
    Task<IReadOnlyList<Category>> GetChildrenAsync(Guid? parentId, CancellationToken cancellationToken);

    /// <summary>Case-insensitive, trimmed name among the children of <paramref name="parentId"/>, ignoring <paramref name="exceptId"/>.</summary>
    Task<bool> SiblingNameExistsAsync(Guid? parentId, string name, Guid? exceptId, CancellationToken cancellationToken);

    Task<bool> SlugExistsAsync(string slug, Guid? exceptId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Position after the last child of <paramref name="parentId"/>.</summary>
    Task<int> NextSortOrderAsync(Guid? parentId, CancellationToken cancellationToken);

    /// <summary>Sets the row version (<c>xmin</c>) the update must match (<c>If-Match</c>).</summary>
    void SetExpectedVersion(Category category, uint version);
}

/// <summary>Serialises category-tree writes (create, move, reorder) with a transaction-scoped advisory lock.</summary>
public interface ICategoryTreeLock
{
    /// <summary>Needs an open transaction.</summary>
    Task LockAsync(CancellationToken cancellationToken);
}

public interface IProductRepository
{
    void Add(Product product);

    /// <summary>The product with its images, tracked.</summary>
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> HasActiveVariantAsync(Guid productId, CancellationToken cancellationToken);

    void SetExpectedVersion(Product product, uint version);
}

public interface IProductVariantRepository
{
    void Add(ProductVariant variant);

    Task<ProductVariant?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>SKUs are stored upper-case, so the check is case-insensitive.</summary>
    Task<bool> SkuExistsAsync(string normalizedSku, Guid? exceptId, CancellationToken cancellationToken);

    Task<int> NextSortOrderAsync(Guid productId, CancellationToken cancellationToken);

    /// <summary>Sets the <c>version</c> the update must match (<c>If-Match</c>, D-041).</summary>
    void SetExpectedVersion(ProductVariant variant, int version);
}

/// <summary>
/// The only writer of <c>stock_qty</c> (docs/05 §4 rule 1): a conditional <c>UPDATE … RETURNING</c> plus one
/// <c>stock_movements</c> row in the current transaction. P4 checkout will reach it through <c>Catalog.Contracts</c>.
/// </summary>
public interface IStockLedger
{
    /// <summary>Locks the variant's stock for the current transaction (the lock its update takes anyway).</summary>
    /// <returns>The locked <c>stock_qty</c>, or <c>null</c> for an unknown variant.</returns>
    Task<int?> LockAsync(Guid variantId, CancellationToken cancellationToken);

    /// <summary>
    /// The movement of any variant that holds this key. Call it after <see cref="LockAsync"/>: only then does it see the row of a request
    /// this one waited for.
    /// </summary>
    Task<StockMovement?> FindByKeyAsync(Guid idempotencyKey, CancellationToken cancellationToken);

    /// <returns>The saved movement (with <c>stock_after</c>), or <c>null</c> when the variant does not exist or the result would be negative.</returns>
    Task<StockMovement?> TryApplyAsync(
        Guid variantId,
        int delta,
        StockMovementReason reason,
        string? note,
        Guid? referenceId,
        Guid? adminUserId,
        CancellationToken cancellationToken);

    /// <summary>
    /// An admin adjustment: as <see cref="TryApplyAsync"/> without a reference id, and the conditional update also
    /// requires <c>stock_qty + delta &lt;= </c><see cref="StockAdjustmentRules.MaxStock"/> (05 §3.2, D-054). The movement keeps the key; a
    /// key that another movement got meanwhile gives a <c>ConstraintViolationException</c> for <see cref="CatalogConstraints.StockMovementKey"/>.
    /// </summary>
    /// <returns>The saved movement, or <c>null</c> when the variant does not exist or the result would leave 0…100 000 000.</returns>
    Task<StockMovement?> TryAdjustAsync(
        Guid variantId,
        int delta,
        StockMovementReason reason,
        string? note,
        Guid? adminUserId,
        Guid idempotencyKey,
        CancellationToken cancellationToken);
}

/// <summary>Read models of single admin resources with their <c>ETag</c> version (no tracking).</summary>
public interface ICatalogAdminReader
{
    Task<Versioned<AdminCategoryResponse>?> GetCategoryAsync(Guid id, CancellationToken cancellationToken);

    Task<Versioned<AdminProductResponse>?> GetProductAsync(Guid id, CancellationToken cancellationToken);

    Task<Versioned<AdminVariantResponse>?> GetVariantAsync(Guid id, CancellationToken cancellationToken);
}
