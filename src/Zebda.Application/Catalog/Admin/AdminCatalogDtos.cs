using Zebda.Application.Catalog.Browse;
using Zebda.Application.Common.Paging;
using Zebda.Domain.Catalog;

namespace Zebda.Application.Catalog.Admin;

/// <summary>A category for the admin (list item, <c>GET {id}</c>, <c>POST</c> 201, <c>PUT</c> 200).</summary>
public sealed record AdminCategoryResponse(
    Guid Id,
    Guid? ParentId,
    string Name,
    string? Slug,
    Guid? ImageId,
    string? ImageUrl,
    int SortOrder,
    int Depth,
    bool IsActive,
    int ProductCount,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary><c>POST</c>/<c>PUT /admin/categories</c>; an empty <c>slug</c> clears it.</summary>
public sealed record CategoryRequest(string Name, string? Slug = null, Guid? ParentId = null, Guid? ImageId = null);

/// <summary><c>PUT /admin/categories/order</c>: exactly the current children of <c>parentId</c> (<c>null</c> = roots).</summary>
public sealed record ReorderCategoriesRequest(Guid? ParentId, IReadOnlyList<Guid> CategoryIds);

/// <summary>A row of <c>GET /admin/products</c>; aggregates over all variants, <c>stockStatus</c> over active ones.</summary>
public sealed record AdminProductListItem(
    Guid Id,
    string Name,
    Guid CategoryId,
    string CategoryName,
    string? ThumbUrl,
    int VariantCount,
    long? MinPrice,
    long? MaxPrice,
    long TotalStock,
    bool IsActive,
    bool HasActiveSale,
    StockStatus? StockStatus,
    DateTime UpdatedAt);

public sealed record AdminProductResponse(
    Guid Id,
    string Name,
    string? Description,
    Guid CategoryId,
    string CategoryName,
    bool IsActive,
    IReadOnlyList<ImageUrls> Images,
    IReadOnlyList<AdminVariantResponse> Variants,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary><c>POST</c>/<c>PUT /admin/products</c>.</summary>
public sealed record ProductRequest(string Name, Guid CategoryId, string? Description = null);

/// <summary><c>PUT /admin/products/{id}/images</c>: 0–10 distinct existing image ids in display order.</summary>
public sealed record SetProductImagesRequest(IReadOnlyList<Guid> ImageIds);

public sealed record AdminVariantResponse(
    Guid Id,
    Guid ProductId,
    string Name,
    string Sku,
    long Price,
    long? SalePrice,
    DateTime? SaleStartsAt,
    DateTime? SaleEndsAt,
    bool IsSaleActive,
    int StockQty,
    int LowStockThreshold,
    StockStatus StockStatus,
    int? MaxPerOrder,
    int SortOrder,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt);

/// <summary><c>POST /admin/products/{id}/variants</c> (needs <c>catalog.write</c> and <c>catalog.pricing</c>); starts with stock 0.</summary>
public sealed record CreateVariantRequest(
    string Name,
    string Sku,
    long Price,
    long? SalePrice = null,
    DateTimeOffset? SaleStartsAt = null,
    DateTimeOffset? SaleEndsAt = null,
    int LowStockThreshold = ProductVariant.DefaultLowStockThreshold,
    int? MaxPerOrder = null);

/// <summary><c>PUT /admin/variants/{id}</c> (<c>If-Match</c>).</summary>
public sealed record UpdateVariantRequest(string Name, string Sku, int LowStockThreshold, int? MaxPerOrder, int SortOrder);

/// <summary><c>PUT /admin/variants/{id}/price</c> (<c>If-Match</c>).</summary>
public sealed record SetVariantPriceRequest(long Price, long? SalePrice = null, DateTimeOffset? SaleStartsAt = null, DateTimeOffset? SaleEndsAt = null);

/// <summary><c>POST /admin/variants/{id}/stock-adjustments</c> (<c>Idempotency-Key</c>).</summary>
public sealed record StockAdjustmentRequest(int Delta, StockMovementReason Reason, string? Note = null);

public sealed record StockMovementResponse(
    Guid Id,
    int Delta,
    StockMovementReason Reason,
    string? Note,
    int StockAfter,
    Guid? ReferenceId,
    Guid? AdminUserId,
    string? AdminFullName,
    DateTime CreatedAt);

public sealed record StockAdjustmentResponse(Guid VariantId, int StockQty, StockMovementResponse Movement);

public sealed record AdminListCategoriesQuery;

public sealed record AdminGetCategoryQuery(Guid Id);

public sealed record UpdateCategoryCommand(Guid Id, uint ExpectedVersion, CategoryRequest Request);

public sealed record SetCategoryActiveCommand(Guid Id, bool Active);

/// <summary><c>GET /admin/products</c>; <c>q</c> matches the normalised name (every token) or a SKU prefix.</summary>
public sealed record AdminListProductsQuery(
    string? Q = null,
    Guid? CategoryId = null,
    bool? IsActive = null,
    bool? OnSale = null,
    string? Stock = null,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize)
{
    /// <summary>The validated <c>stock</c> filter (<c>LowStock</c> or <c>OutOfStock</c>, case-insensitive names only).</summary>
    public StockStatus? StockFilter => StockFilters.TryParse(Stock, out var status) ? status : null;
}

/// <summary>The admin <c>stock</c> filter values: names only (no numbers), <c>Available</c> is not a filter.</summary>
public static class StockFilters
{
    public static bool TryParse(string? value, out StockStatus? status)
    {
        status = null;
        if (value is null)
        {
            return true;
        }

        foreach (var candidate in new[] { StockStatus.LowStock, StockStatus.OutOfStock })
        {
            if (string.Equals(candidate.ToString(), value.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                status = candidate;
                return true;
            }
        }

        return false;
    }
}

public sealed record AdminGetProductQuery(Guid Id);

public sealed record UpdateProductCommand(Guid Id, uint ExpectedVersion, ProductRequest Request);

public sealed record SetProductActiveCommand(Guid Id, bool Active);

public sealed record SetProductImagesCommand(Guid Id, SetProductImagesRequest Request);

public sealed record CreateVariantCommand(Guid ProductId, CreateVariantRequest Request);

public sealed record AdminGetVariantQuery(Guid Id);

public sealed record UpdateVariantCommand(Guid Id, int ExpectedVersion, UpdateVariantRequest Request);

public sealed record SetVariantActiveCommand(Guid Id, bool Active);

public sealed record SetVariantPriceCommand(Guid Id, int ExpectedVersion, SetVariantPriceRequest Request);

public sealed record AdjustStockCommand(Guid VariantId, Guid IdempotencyKey, StockAdjustmentRequest Request);

public sealed record ListStockMovementsQuery(Guid VariantId, int Page = 1, int PageSize = Paging.DefaultPageSize);
