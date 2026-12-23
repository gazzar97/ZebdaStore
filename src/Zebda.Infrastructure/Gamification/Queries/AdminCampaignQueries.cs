using Microsoft.EntityFrameworkCore;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Common;
using Zebda.Application.Common.Paging;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Admin;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Gamification.Queries;

internal sealed class CampaignAdminReader(ZebdaDbContext dbContext, ICampaignType campaignType, TimeProvider timeProvider) : ICampaignAdminReader
{
    public async Task<Versioned<AdminCampaignResponse>?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await dbContext.Campaigns.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new { Entity = c, Version = EF.Property<uint>(c, RowVersion.PropertyName) })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return null;
        }

        var campaign = row.Entity;
        return new(
            new AdminCampaignResponse(
                campaign.Id,
                campaign.Type,
                campaign.Name,
                campaign.Title,
                campaign.Description,
                campaign.BannerImageId,
                CatalogImageLinks.Large(campaign.BannerImageId),
                campaign.StartsAt.UtcDateTime,
                campaign.EndsAt.UtcDateTime,
                campaign.Priority,
                campaign.BudgetLimit,
                campaign.RewardCostCommitted,
                campaign.Status,
                campaign.IsLive(timeProvider.GetUtcNow()),
                campaign.PausedByBudget,
                campaign.Rules,
                campaignType.Summarise(campaign.Rules),
                campaign.CreatedAt.UtcDateTime,
                campaign.UpdatedAt.UtcDateTime),
            row.Version);
    }
}

/// <summary><c>GET /admin/campaigns</c>: name contains <c>q</c> (case-insensitive), status; order <c>updated_at desc, id</c>. Does not load the rules.</summary>
internal sealed class AdminListCampaignsQueryHandler(ZebdaDbContext dbContext, TimeProvider timeProvider)
    : IQueryHandler<AdminListCampaignsQuery, PagedResponse<AdminCampaignListItem>>
{
    public async Task<PagedResponse<AdminCampaignListItem>> HandleAsync(AdminListCampaignsQuery query, CancellationToken cancellationToken)
    {
        var campaigns = dbContext.Campaigns.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var pattern = $"%{RawSql.EscapeLike(query.Q.Trim())}%";
            campaigns = campaigns.Where(c => EF.Functions.ILike(c.Name, pattern, "\\"));
        }

        if (query.StatusFilter is { } status)
        {
            campaigns = campaigns.Where(c => c.Status == status);
        }

        var total = await campaigns.CountAsync(cancellationToken);
        if (Paging.OffsetOf(query.Page, query.PageSize, total) is not { } offset)
        {
            return new([], query.Page, query.PageSize, total);
        }

        var rows = await campaigns
            .OrderByDescending(c => c.UpdatedAt).ThenBy(c => c.Id)
            .Skip(offset).Take(query.PageSize)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Title,
                c.Status,
                c.PausedByBudget,
                c.StartsAt,
                c.EndsAt,
                c.Priority,
                c.BudgetLimit,
                c.RewardCostCommitted,
                c.UpdatedAt,
            })
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        var items = rows.Select(c => new AdminCampaignListItem(
                c.Id,
                c.Name,
                c.Title,
                c.Status,
                Campaign.IsLive(c.Status, c.StartsAt, c.EndsAt, now),
                c.PausedByBudget,
                c.StartsAt.UtcDateTime,
                c.EndsAt.UtcDateTime,
                c.Priority,
                c.BudgetLimit,
                c.RewardCostCommitted,
                c.UpdatedAt.UtcDateTime))
            .ToList();
        return new(items, query.Page, query.PageSize, total);
    }
}
