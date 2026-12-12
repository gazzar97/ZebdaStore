using Zebda.ApiClient;

namespace Zebda.Admin.Tests;

/// <summary>Catalog DTO builders for the Admin component tests.</summary>
internal static class CatalogFakes
{
    public static AdminProductListItem Row(string name, bool active = false, string? thumb = null) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        CategoryId = Guid.NewGuid(),
        CategoryName = "ألبان",
        ThumbUrl = thumb,
        VariantCount = 2,
        MinPrice = 4500,
        MaxPrice = 125000,
        TotalStock = 12,
        IsActive = active,
        StockStatus = StockStatus.LowStock,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    public static PagedResponseOfAdminProductListItem Page(params AdminProductListItem[] rows) =>
        new() { Items = rows, Page = 1, PageSize = 20, TotalCount = rows.Length };

    public static AdminCategoryResponse Category(string name, Guid? parentId = null, int depth = 1, int sortOrder = 0, int productCount = 0, bool active = true) => new()
    {
        Id = Guid.NewGuid(),
        ParentId = parentId,
        Name = name,
        SortOrder = sortOrder,
        Depth = depth,
        IsActive = active,
        ProductCount = productCount,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    public static AdminVariantResponse Variant(string name = "٥٠٠ جم", int stock = 7) => new()
    {
        Id = Guid.NewGuid(),
        ProductId = Guid.NewGuid(),
        Name = name,
        Sku = "CHE-500",
        Price = 4500,
        StockQty = stock,
        LowStockThreshold = 5,
        StockStatus = stock == 0 ? StockStatus.OutOfStock : StockStatus.Available,
        IsActive = true,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    public static AdminProductResponse Product(params AdminVariantResponse[] variants) => new()
    {
        Id = Guid.NewGuid(),
        Name = "جبنة بيضاء",
        CategoryId = Guid.NewGuid(),
        CategoryName = "ألبان",
        IsActive = true,
        Images = [],
        Variants = variants,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    public static ImageUrls Image()
    {
        var id = Guid.NewGuid();
        return new ImageUrls { Id = id, ThumbUrl = $"/api/v1/images/{id}/thumb", MediumUrl = $"/api/v1/images/{id}/medium", LargeUrl = $"/api/v1/images/{id}/large" };
    }
}
