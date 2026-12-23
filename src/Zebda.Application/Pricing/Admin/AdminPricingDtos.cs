using Zebda.Application.Common.Paging;
using Zebda.Domain.Common;
using Zebda.Domain.Pricing;

namespace Zebda.Application.Pricing.Admin;

/// <summary>A promotion target with its catalogue name (<c>null</c> when the product/category no longer exists).</summary>
public sealed record PromotionTarget(Guid Id, string? Name);

/// <summary>A promotion for the admin (list item, <c>GET {id}</c>, <c>POST</c> 201, <c>PUT</c> 200).</summary>
public sealed record PromotionResponse(
    Guid Id,
    string Name,
    PromotionScope Scope,
    IReadOnlyList<PromotionTarget> Targets,
    DiscountType DiscountType,
    long Value,
    long? MinSubtotal,
    long? MaxDiscount,
    DateTime StartsAt,
    DateTime? EndsAt,
    int Priority,
    bool IsStackable,
    MarketingStatus Status,
    bool IsLive,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary><c>POST</c>/<c>PUT /admin/promotions</c>.</summary>
public sealed record PromotionRequest(
    string Name,
    PromotionScope Scope,
    IReadOnlyList<Guid> TargetIds,
    DiscountType DiscountType,
    long Value,
    long? MinSubtotal,
    long? MaxDiscount,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    int Priority,
    bool IsStackable)
{
    /// <summary>With the dates as they are stored, so the checks and the audit row see the same values as the table.</summary>
    public PromotionValues ToValues() =>
        new(
            Name,
            Scope,
            TargetIds ?? [],
            DiscountType,
            Value,
            MinSubtotal,
            MaxDiscount,
            UtcTime.ToStored(StartsAt),
            EndsAt is { } endsAt ? UtcTime.ToStored(endsAt) : null,
            Priority,
            IsStackable);
}

/// <summary>A promo code for the admin (list item, <c>GET {id}</c>, <c>POST</c> 201, <c>PUT</c> 200).</summary>
public sealed record PromoCodeResponse(
    Guid Id,
    string Code,
    DiscountType DiscountType,
    long Value,
    long? MinSubtotal,
    long? MaxDiscount,
    int? UsageLimitTotal,
    int UsageLimitPerCustomer,
    int TimesRedeemed,
    bool NewCustomersOnly,
    DateTime StartsAt,
    DateTime? EndsAt,
    bool IsStackable,
    MarketingStatus Status,
    bool IsLive,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

/// <summary><c>POST</c>/<c>PUT /admin/promo-codes</c>; <c>code</c> <c>null</c> → generated on create, unchanged on update.</summary>
public sealed record PromoCodeRequest(
    string? Code,
    DiscountType DiscountType,
    long Value,
    long? MinSubtotal,
    long? MaxDiscount,
    int? UsageLimitTotal,
    int UsageLimitPerCustomer,
    bool NewCustomersOnly,
    DateTimeOffset StartsAt,
    DateTimeOffset? EndsAt,
    bool IsStackable)
{
    /// <summary>With the dates as they are stored, so the checks and the audit row see the same values as the table.</summary>
    public PromoCodeValues ToValues() =>
        new(
            string.IsNullOrWhiteSpace(Code) ? null : Code,
            DiscountType,
            Value,
            MinSubtotal,
            MaxDiscount,
            UsageLimitTotal,
            UsageLimitPerCustomer,
            NewCustomersOnly,
            UtcTime.ToStored(StartsAt),
            EndsAt is { } endsAt ? UtcTime.ToStored(endsAt) : null,
            IsStackable);
}

/// <summary>Lifecycle actions (06 §3.5).</summary>
public enum MarketingAction
{
    Activate,
    Pause,
    End,
}

/// <summary><c>GET /admin/promotions</c>: <c>q</c> = name contains (case-insensitive); <c>status</c> = <c>MarketingStatus</c> name.</summary>
public sealed record AdminListPromotionsQuery(string? Q = null, string? Status = null, int Page = 1, int PageSize = Paging.DefaultPageSize)
{
    public MarketingStatus? StatusFilter => MarketingStatusFilter.TryParse(Status, out var status) ? status : null;
}

/// <summary><c>GET /admin/promo-codes</c>: <c>q</c> = code prefix (upper-cased); <c>status</c> = <c>MarketingStatus</c> name.</summary>
public sealed record AdminListPromoCodesQuery(string? Q = null, string? Status = null, int Page = 1, int PageSize = Paging.DefaultPageSize)
{
    public MarketingStatus? StatusFilter => MarketingStatusFilter.TryParse(Status, out var status) ? status : null;
}

public sealed record AdminGetPromotionQuery(Guid Id);

public sealed record UpdatePromotionCommand(Guid Id, uint ExpectedVersion, PromotionRequest Request);

public sealed record SetPromotionStatusCommand(Guid Id, MarketingAction Action);

public sealed record AdminGetPromoCodeQuery(Guid Id);

public sealed record UpdatePromoCodeCommand(Guid Id, uint ExpectedVersion, PromoCodeRequest Request);

public sealed record SetPromoCodeStatusCommand(Guid Id, MarketingAction Action);

/// <summary>The admin <c>status</c> filter: case-insensitive <c>MarketingStatus</c> names only (no numbers).</summary>
public static class MarketingStatusFilter
{
    public static bool TryParse(string? value, out MarketingStatus? status)
    {
        status = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        foreach (var candidate in Enum.GetValues<MarketingStatus>())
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

/// <summary>
/// <c>GET /admin/promo-codes/{id}/redemptions</c> (06 §3.5): newest first; <c>status</c> = <c>Applied</c> / <c>Reversed</c>
/// (case-insensitive) or empty.
/// </summary>
public sealed record AdminListPromoCodeRedemptionsQuery(Guid PromoCodeId, string? Status = null, int Page = 1, int PageSize = Paging.DefaultPageSize)
{
    public PromoCodeRedemptionStatus? StatusFilter => RedemptionStatusFilter.TryParse(Status, out var status) ? status : null;
}

/// <summary>A use of a promo code; <c>orderNumber</c>/<c>customerName</c> from the Ordering contract (<c>null</c> if the order is unknown).</summary>
public sealed record PromoCodeRedemptionResponse(
    Guid Id,
    Guid OrderId,
    string? OrderNumber,
    Guid CustomerId,
    string? CustomerName,
    long Amount,
    PromoCodeRedemptionStatus Status,
    DateTime CreatedAt);

/// <summary>The redemptions <c>status</c> filter: case-insensitive names only (no numbers).</summary>
public static class RedemptionStatusFilter
{
    public static bool TryParse(string? value, out PromoCodeRedemptionStatus? status)
    {
        status = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var trimmed = value.Trim();
        if (trimmed.Any(char.IsDigit) || !Enum.TryParse<PromoCodeRedemptionStatus>(trimmed, ignoreCase: true, out var parsed))
        {
            return false;
        }

        status = parsed;
        return true;
    }
}
