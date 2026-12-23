using Microsoft.EntityFrameworkCore;
using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Pricing.Admin;
using Zebda.Domain.Common;
using Zebda.Domain.Pricing;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Pricing.Queries;

/// <summary>
/// <c>GET /admin/promo-codes/{id}/redemptions</c> (06 §3.5, A11): newest first; order number and customer name come from
/// the Ordering contract (order snapshots, so an anonymised customer shows «عميل محذوف»).
/// </summary>
internal sealed class AdminListPromoCodeRedemptionsQueryHandler(ZebdaDbContext dbContext, IOrderReferences orders)
    : IQueryHandler<AdminListPromoCodeRedemptionsQuery, Result<PagedResponse<PromoCodeRedemptionResponse>>>
{
    public async Task<Result<PagedResponse<PromoCodeRedemptionResponse>>> HandleAsync(AdminListPromoCodeRedemptionsQuery query, CancellationToken cancellationToken)
    {
        if (!await dbContext.PromoCodes.AnyAsync(c => c.Id == query.PromoCodeId, cancellationToken))
        {
            return PricingErrors.NotFound;
        }

        var redemptions = dbContext.PromoCodeRedemptions.AsNoTracking().Where(r => r.PromoCodeId == query.PromoCodeId);
        if (query.StatusFilter is { } status)
        {
            redemptions = redemptions.Where(r => r.Status == status);
        }

        var total = await redemptions.CountAsync(cancellationToken);
        var page = Paging.OffsetOf(query.Page, query.PageSize, total) is not { } offset
            ? []
            : await redemptions
                .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
                .Skip(offset).Take(query.PageSize)
                .ToListAsync(cancellationToken);
        var references = page.Count == 0
            ? new Dictionary<Guid, OrderReference>()
            : await orders.GetAsync(page.Select(r => r.OrderId).Distinct().ToList(), cancellationToken);

        var items = page.Select(r =>
            {
                var reference = references.GetValueOrDefault(r.OrderId);
                return new PromoCodeRedemptionResponse(
                    r.Id, r.OrderId, reference?.OrderNumber, r.CustomerId, reference?.CustomerName, r.Amount, r.Status, r.CreatedAt.UtcDateTime);
            })
            .ToList();
        return new PagedResponse<PromoCodeRedemptionResponse>(items, query.Page, query.PageSize, total);
    }
}
