using Microsoft.AspNetCore.Mvc;
using Zebda.Application.Common.Paging;
using Zebda.Application.Ordering;

namespace Zebda.Api.Endpoints.Ordering;

/// <summary>Query string of <c>GET /orders</c> (docs/06 §2.5).</summary>
public sealed class OrdersQueryParameters
{
    /// <summary>An <c>OrderStatus</c> name (case-insensitive); documented as the <c>OrderStatus</c> enum.</summary>
    [FromQuery(Name = "status")]
    public string? Status { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public ListOrdersQuery ToQuery(Guid customerId) => new(customerId, Status, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}

/// <summary>Query string of <c>GET /admin/orders</c> (docs/06 §3.3).</summary>
public sealed class AdminOrdersQueryParameters
{
    /// <summary>Repeatable <c>OrderStatus</c> names; documented as an array of the <c>OrderStatus</c> enum.</summary>
    [FromQuery(Name = "status")]
    public string[]? Status { get; init; }

    /// <summary>UTC instant on <c>placedAt</c>, inclusive.</summary>
    [FromQuery(Name = "from")]
    public DateTimeOffset? From { get; init; }

    /// <summary>UTC instant on <c>placedAt</c>, exclusive.</summary>
    [FromQuery(Name = "to")]
    public DateTimeOffset? To { get; init; }

    [FromQuery(Name = "q")]
    public string? Q { get; init; }

    [FromQuery(Name = "isGroup")]
    public bool? IsGroup { get; init; }

    [FromQuery(Name = "customerId")]
    public Guid? CustomerId { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public AdminListOrdersQuery ToQuery() => new(Status, From, To, Q, IsGroup, CustomerId, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}
