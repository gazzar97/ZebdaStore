using Microsoft.AspNetCore.Mvc;
using Zebda.Application.Common.Paging;
using Zebda.Application.Pricing.Admin;

namespace Zebda.Api.Endpoints.Pricing;

/// <summary>Query string of <c>GET /admin/promotions</c> and <c>GET /admin/promo-codes</c> (docs/06 §3.5).</summary>
public sealed class MarketingListQueryParameters
{
    [FromQuery(Name = "q")]
    public string? Q { get; init; }

    /// <summary><c>Draft</c>, <c>Active</c>, <c>Paused</c>, <c>Ended</c> (case-insensitive); documented as the <c>MarketingStatus</c> enum.</summary>
    [FromQuery(Name = "status")]
    public string? Status { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public AdminListPromotionsQuery ToPromotionsQuery() => new(Q, Status, Page ?? 1, PageSize ?? Paging.DefaultPageSize);

    public AdminListPromoCodesQuery ToPromoCodesQuery() => new(Q, Status, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}

/// <summary>Query string of <c>GET /admin/promo-codes/{id}/redemptions</c> (docs/06 §3.5).</summary>
public sealed class RedemptionsQueryParameters
{
    /// <summary><c>Applied</c> or <c>Reversed</c> (case-insensitive); documented as the <c>PromoCodeRedemptionStatus</c> enum.</summary>
    [FromQuery(Name = "status")]
    public string? Status { get; init; }

    [FromQuery(Name = "page")]
    public int? Page { get; init; }

    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }

    public AdminListPromoCodeRedemptionsQuery ToQuery(Guid promoCodeId) => new(promoCodeId, Status, Page ?? 1, PageSize ?? Paging.DefaultPageSize);
}
