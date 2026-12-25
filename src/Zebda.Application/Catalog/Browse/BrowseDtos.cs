using System.ComponentModel.DataAnnotations;
using Zebda.Application.Common.Paging;
using Zebda.Application.Gamification.Contracts;
using Zebda.Domain.Catalog;

namespace Zebda.Application.Catalog.Browse;

/// <summary>A visible category in tree order (docs/06 §2.3 <c>GET /categories</c>).</summary>
public sealed record CategoryResponse(Guid Id, Guid? ParentId, string Name, string? Slug, string? ImageUrl, int SortOrder, int Depth);

/// <summary><c>GET /home</c>.</summary>
/// <param name="Campaigns">The first live group-order campaigns, at most <see cref="MaxCampaigns"/>; empty when there are none.</param>
public sealed record HomeResponse(
    IReadOnlyList<CategoryResponse> Categories,
    IReadOnlyList<ProductCard> OnSale,
    IReadOnlyList<ProductCard> Newest,
    IReadOnlyList<ActiveCampaign> Campaigns)
{
    public const int MaxCampaigns = 5;
}

/// <summary>A product in lists; prices are those of the card variant (docs/06 §2.3).</summary>
public sealed record ProductCard(
    Guid Id,
    string Name,
    string? ImageUrl,
    long FromPrice,
    long? FromSalePrice,
    bool HasMultipleVariants,
    StockStatus Availability,
    IReadOnlyList<string> PromotionBadges);

/// <summary>The three rendition URLs of one image.</summary>
public sealed record ImageUrls(Guid Id, string ThumbUrl, string MediumUrl, string LargeUrl);

/// <summary>An active variant on the product page; <c>salePrice</c>/<c>saleEndsAt</c> only while the sale is active.</summary>
public sealed record ProductVariantResponse(
    Guid Id,
    string Name,
    long Price,
    long? SalePrice,
    DateTime? SaleEndsAt,
    StockStatus Availability,
    int? MaxPerOrder);

/// <summary><c>GET /products/{id}</c>.</summary>
public sealed record ProductDetails(
    Guid Id,
    string Name,
    string? Description,
    Guid CategoryId,
    string CategoryName,
    IReadOnlyList<ImageUrls> Images,
    IReadOnlyList<ProductVariantResponse> Variants,
    IReadOnlyList<string> PromotionBadges);

/// <summary>Sort of <c>GET /products</c> (query values are case-insensitive).</summary>
public enum ProductSort
{
    Relevance,
    Newest,
    PriceAsc,
    PriceDesc,
}

public static class ProductSorts
{
    /// <summary>Case-insensitive names only (no numeric values).</summary>
    public static bool TryParse(string? value, out ProductSort sort)
    {
        foreach (var candidate in Enum.GetValues<ProductSort>())
        {
            if (string.Equals(candidate.ToString(), value?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                sort = candidate;
                return true;
            }
        }

        sort = default;
        return false;
    }

    /// <summary>Default <c>Relevance</c> with a text filter, else <c>Newest</c>; <c>Relevance</c> without one = <c>Newest</c>.</summary>
    public static ProductSort Effective(ProductSort? requested, bool hasText)
    {
        var sort = requested ?? (hasText ? ProductSort.Relevance : ProductSort.Newest);
        return sort == ProductSort.Relevance && !hasText ? ProductSort.Newest : sort;
    }
}

public sealed record ListCategoriesQuery;

public sealed record GetHomeQuery;

/// <summary><c>GET /products</c>; <c>Sort</c> is the raw query value (validated, then parsed with <see cref="ProductSorts"/>).</summary>
public sealed record ListProductsQuery(
    Guid? CategoryId = null,
    string? Q = null,
    bool? OnSale = null,
    string? Sort = null,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize);

public sealed record GetProductQuery(Guid Id);

/// <summary>Section <c>Catalog:Home</c>.</summary>
public sealed class CatalogHomeOptions
{
    public const string SectionName = "Catalog:Home";

    [Range(1, 50)]
    public int SectionSize { get; set; } = 10;
}
