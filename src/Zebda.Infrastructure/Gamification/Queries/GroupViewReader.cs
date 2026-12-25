using Microsoft.EntityFrameworkCore;
using Zebda.Application.Common.Paging;
using Zebda.Application.Gamification;
using Zebda.Domain.Gamification.Groups;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Gamification.Queries;

/// <summary><see cref="IGroupViewReader"/>: always the same number of queries, whoever is in the group and however long the page is.</summary>
internal sealed class GroupViewReader(ZebdaDbContext dbContext) : IGroupViewReader
{
    public async Task<GroupHead?> GetHeadAsync(Guid groupOrderId, CancellationToken cancellationToken) =>
        await (from grp in dbContext.GroupOrders.AsNoTracking()
               join campaign in dbContext.Campaigns on grp.CampaignId equals campaign.Id
               where grp.Id == groupOrderId
               select new GroupHead(grp.Status, grp.ExpiresAt, grp.InviteCode, campaign.Title, grp.OrderId))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<GroupInvite?> GetInviteAsync(string inviteCode, CancellationToken cancellationToken) =>
        await (from grp in dbContext.GroupOrders.AsNoTracking()
               join campaign in dbContext.Campaigns on grp.CampaignId equals campaign.Id
               where grp.InviteCode == inviteCode
               select new GroupInvite(
                   grp.Status,
                   grp.ExpiresAt,
                   grp.OrganiserId,
                   campaign.Title,
                   grp.RulesSnapshot,
                   dbContext.GroupOrderMembers.Count(m => m.GroupOrderId == grp.Id && m.Role == GroupMemberRole.Member && m.Status == GroupMemberStatus.Active)))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<PagedResponse<MyGroup>> ListMineAsync(
        Guid customerId, GroupOrderStatus? status, DateTimeOffset now, int page, int pageSize, CancellationToken cancellationToken)
    {
        var groups = InStatus(status, now);
        var mine = from member in dbContext.GroupOrderMembers.AsNoTracking()
                   join grp in groups on member.GroupOrderId equals grp.Id
                   join campaign in dbContext.Campaigns on grp.CampaignId equals campaign.Id
                   where member.CustomerId == customerId && member.Status == GroupMemberStatus.Active
                   select new { Viewer = member, Group = grp, campaign.Title };

        var total = await mine.CountAsync(cancellationToken);
        if (Paging.OffsetOf(page, pageSize, total) is not { } offset)
        {
            return new([], page, pageSize, total);
        }

        var rows = await mine
            .OrderByDescending(m => m.Group.CreatedAt).ThenByDescending(m => m.Group.Id)
            .Skip(offset).Take(pageSize)
            .Select(m => new MyGroup(
                m.Group.Id,
                m.Title,
                m.Group.OrganiserId,
                m.Viewer.Role,
                m.Group.Status,
                dbContext.GroupOrderMembers.Count(o => o.GroupOrderId == m.Group.Id && o.Role == GroupMemberRole.Member && o.Status == GroupMemberStatus.Active),
                m.Group.ExpiresAt,
                m.Group.CreatedAt))
            .ToListAsync(cancellationToken);
        return new(rows, page, pageSize, total);
    }

    /// <summary>The same rule as <see cref="GroupOrder.StatusAt(GroupOrderStatus, DateTimeOffset, DateTimeOffset)"/>, in SQL.</summary>
    private IQueryable<GroupOrder> InStatus(GroupOrderStatus? status, DateTimeOffset now)
    {
        var groups = dbContext.GroupOrders.AsNoTracking();
        return status switch
        {
            null => groups,
            GroupOrderStatus.Open => groups.Where(g => g.Status == GroupOrderStatus.Open && g.ExpiresAt > now),
            GroupOrderStatus.Expired => groups.Where(g => g.Status == GroupOrderStatus.Expired || (g.Status == GroupOrderStatus.Open && g.ExpiresAt <= now)),
            _ => groups.Where(g => g.Status == status),
        };
    }
}
