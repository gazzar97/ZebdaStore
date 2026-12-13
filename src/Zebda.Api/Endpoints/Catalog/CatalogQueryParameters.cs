using Microsoft.AspNetCore.Mvc;
using Zebda.Application.Catalog.Admin;
using Zebda.Application.Catalog.Browse;
using Zebda.Application.Common.Paging;
using Zebda.Domain.Catalog;

namespace Zebda.Api.Endpoints.Catalog;

/// <summary>Query string of <c>GET /products</c> (docs/06 §2.3).</summary>
public sealed class ProductsQueryParameters
{
    [FromQuery(Name = "categoryId")]
    public Guid? CategoryId { get; init; }

    [FromQuery(Name = "q")]
    public string? Q { get; init; }

    [FromQuery(Name = "onSale")]
    public bool? OnSale { get; init; }

    /// <summary><c>Relevance</c>, <c>Newest</c>, <c>PriceAsc</c>, <c>PriceDesc</c> (case-insensitive); documented as the <c>ProductSort</c> enum.</summary>
    [FromQuery(Name = "sort")]
    public string? Sort { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public ListProductsQuery ToQuery() => new(CategoryId, Q, OnSale, Sort, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}

/// <summary>Query string of <c>GET /admin/products</c> (docs/06 §3.2).</summary>
public sealed class AdminProductsQueryParameters
{
    [FromQuery(Name = "q")]
    public string? Q { get; init; }

    [FromQuery(Name = "categoryId")]
    public Guid? CategoryId { get; init; }

    [FromQuery(Name = "isActive")]
    public bool? IsActive { get; init; }

    [FromQuery(Name = "onSale")]
    public bool? OnSale { get; init; }

    /// <summary><c>LowStock</c> or <c>OutOfStock</c>.</summary>
    [FromQuery(Name = "stock")]
    public string? Stock { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public AdminListProductsQuery ToQuery() => new(Q, CategoryId, IsActive, OnSale, Stock, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}

/// <summary>Query string of <c>GET /admin/variants/{id}/stock-movements</c>.</summary>
public sealed class PageQueryParameters
{
    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }
}
