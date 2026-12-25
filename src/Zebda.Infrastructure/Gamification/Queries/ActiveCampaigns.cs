using Microsoft.EntityFrameworkCore;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Gamification.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Gamification.Queries;

/// <summary><see cref="IActiveCampaigns"/>: one query. The condition is that of <see cref="Campaign.IsLive(DateTimeOffset)"/>, in SQL.</summary>
internal sealed class ActiveCampaigns(ZebdaDbContext dbContext, TimeProvider timeProvider) : IActiveCampaigns
{
    public async Task<IReadOnlyList<ActiveCampaign>> GetAsync(int? limit, CancellationToken cancellationToken)
    {
        var now = UtcTime.ToStored(timeProvider.GetUtcNow());
        IQueryable<Campaign> live = dbContext.Campaigns.AsNoTracking()
            .Where(c => c.Status == CampaignStatus.Active && c.StartsAt <= now && c.EndsAt > now)
            .OrderBy(c => c.Priority).ThenBy(c => c.Id);
        if (limit is { } count)
        {
            live = live.Take(count);
        }

        var rows = await live.Select(c => new { c.Id, c.Title, c.Description, c.BannerImageId, c.EndsAt, c.Rules }).ToListAsync(cancellationToken);
        return
        [
            .. rows.Select(c => new ActiveCampaign(
                c.Id,
                c.Title,
                c.Description,
                CatalogImageLinks.Large(c.BannerImageId),
                CampaignSummary.Friend(c.Rules.Participation, c.Rules.Eligibility.Invitees),
                [.. c.Rules.OrganiserReward.Tiers.Select(t => new ActiveCampaignTier(t.QualifyingMembers, CampaignSummary.Tier(c.Rules.OrganiserReward, t)))],
                CampaignSummary.InviteeOrNull(c.Rules.InviteeReward),
                c.Rules.Group.JoinWindowMinutes,
                c.Rules.Group.MaxMembers,
                c.EndsAt.UtcDateTime)),
        ];
    }
}
