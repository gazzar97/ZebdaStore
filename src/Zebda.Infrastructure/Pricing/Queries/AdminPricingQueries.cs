using Microsoft.EntityFrameworkCore;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Common;
using Zebda.Application.Common.Paging;
using Zebda.Application.Pricing;
using Zebda.Application.Pricing.Admin;
using Zebda.Domain.Pricing;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Pricing.Queries;

/// <summary>Maps promotions and promo codes to admin responses (targets named through the Catalog contract).</summary>
internal sealed class PricingAdminMapper(ICatalogLookup catalog, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<PromotionResponse>> ToResponsesAsync(IReadOnlyList<Promotion> promotions, CancellationToken cancellationToken)
    {
        var productIds = promotions.Where(p => p.Scope == PromotionScope.Product).SelectMany(p => p.TargetIds).Distinct().ToList();
        var categoryIds = promotions.Where(p => p.Scope == PromotionScope.Category).SelectMany(p => p.TargetIds).Distinct().ToList();
        var productNames = productIds.Count == 0 ? new Dictionary<Guid, string>() : await catalog.GetProductNamesAsync(productIds, cancellationToken);
        var categoryNames = categoryIds.Count == 0 ? new Dictionary<Guid, string>() : await catalog.GetCategoryNamesAsync(categoryIds, cancellationToken);
        var now = timeProvider.GetUtcNow();

        return promotions.Select(p =>
            {
                var names = p.Scope == PromotionScope.Product ? productNames : categoryNames;
                var targets = p.TargetIds.Select(id => new PromotionTarget(id, names.TryGetValue(id, out var name) ? name : null)).ToList();
                return new PromotionResponse(
                    p.Id,
                    p.Name,
                    p.Scope,
                    targets,
                    p.DiscountType,
                    p.Value,
                    p.MinSubtotal,
                    p.MaxDiscount,
                    p.StartsAt.UtcDateTime,
                    p.EndsAt?.UtcDateTime,
                    p.Priority,
                    p.IsStackable,
                    p.Status,
                    p.IsLive(now),
                    p.CreatedAt.UtcDateTime,
                    p.UpdatedAt.UtcDateTime);
            })
            .ToList();
    }

    public PromoCodeResponse ToResponse(PromoCode c) =>
        new(
            c.Id,
            c.Code,
            c.DiscountType,
            c.Value,
            c.MinSubtotal,
            c.MaxDiscount,
            c.UsageLimitTotal,
            c.UsageLimitPerCustomer,
            c.TimesRedeemed,
            c.NewCustomersOnly,
            c.StartsAt.UtcDateTime,
            c.EndsAt?.UtcDateTime,
            c.IsStackable,
            c.Status,
            c.IsLive(timeProvider.GetUtcNow()),
            c.CreatedAt.UtcDateTime,
            c.UpdatedAt.UtcDateTime);
}

internal sealed class PricingAdminReader(ZebdaDbContext dbContext, PricingAdminMapper mapper) : IPricingAdminReader
{
    public async Task<Versioned<PromotionResponse>?> GetPromotionAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await dbContext.Promotions.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new { Entity = p, Version = EF.Property<uint>(p, RowVersion.PropertyName) })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var responses = await mapper.ToResponsesAsync([row.Entity], cancellationToken);
        return new Versioned<PromotionResponse>(responses[0], row.Version);
    }

    public async Task<Versioned<PromoCodeResponse>?> GetPromoCodeAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await dbContext.PromoCodes.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new { Entity = c, Version = EF.Property<uint>(c, RowVersion.PropertyName) })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : new Versioned<PromoCodeResponse>(mapper.ToResponse(row.Entity), row.Version);
    }
}

/// <summary><c>GET /admin/promotions</c>: name contains <c>q</c> (case-insensitive), status; order <c>updated_at desc, id</c>.</summary>
internal sealed class AdminListPromotionsQueryHandler(ZebdaDbContext dbContext, PricingAdminMapper mapper)
    : IQueryHandler<AdminListPromotionsQuery, PagedResponse<PromotionResponse>>
{
    public async Task<PagedResponse<PromotionResponse>> HandleAsync(AdminListPromotionsQuery query, CancellationToken cancellationToken)
    {
        var promotions = dbContext.Promotions.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var pattern = $"%{RawSql.EscapeLike(query.Q.Trim())}%";
            promotions = promotions.Where(p => EF.Functions.ILike(p.Name, pattern, "\\"));
        }

        if (query.StatusFilter is { } status)
        {
            promotions = promotions.Where(p => p.Status == status);
        }

        var total = await promotions.CountAsync(cancellationToken);
        var page = Paging.OffsetOf(query.Page, query.PageSize, total) is not { } offset
            ? []
            : await promotions
                .OrderByDescending(p => p.UpdatedAt).ThenBy(p => p.Id)
                .Skip(offset).Take(query.PageSize)
                .ToListAsync(cancellationToken);
        return new PagedResponse<PromotionResponse>(await mapper.ToResponsesAsync(page, cancellationToken), query.Page, query.PageSize, total);
    }
}

/// <summary><c>GET /admin/promo-codes</c>: code prefix <c>q</c> (normalised to upper case), status; order <c>updated_at desc, id</c>.</summary>
internal sealed class AdminListPromoCodesQueryHandler(ZebdaDbContext dbContext, PricingAdminMapper mapper)
    : IQueryHandler<AdminListPromoCodesQuery, PagedResponse<PromoCodeResponse>>
{
    public async Task<PagedResponse<PromoCodeResponse>> HandleAsync(AdminListPromoCodesQuery query, CancellationToken cancellationToken)
    {
        var codes = dbContext.PromoCodes.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var prefix = $"{RawSql.EscapeLike(query.Q.Trim().ToUpperInvariant())}%";
            codes = codes.Where(c => EF.Functions.Like(c.Code, prefix, "\\"));
        }

        if (query.StatusFilter is { } status)
        {
            codes = codes.Where(c => c.Status == status);
        }

        var total = await codes.CountAsync(cancellationToken);
        var page = Paging.OffsetOf(query.Page, query.PageSize, total) is not { } offset
            ? []
            : await codes
                .OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id)
                .Skip(offset).Take(query.PageSize)
                .ToListAsync(cancellationToken);
        return new PagedResponse<PromoCodeResponse>(page.Select(mapper.ToResponse).ToList(), query.Page, query.PageSize, total);
    }
}
