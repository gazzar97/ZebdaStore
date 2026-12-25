using Microsoft.EntityFrameworkCore;
using Zebda.Application.Gamification;
using Zebda.Application.Gamification.Groups;
using Zebda.Domain.Gamification.Groups;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Gamification.Queries;

/// <summary><see cref="IGroupDataReader"/>: always the same queries, one per fact, whoever is in the group.</summary>
internal sealed class GroupDataReader(ZebdaDbContext dbContext) : IGroupDataReader
{
    private const int WebJoinMinutes = 10;

    public async Task<GroupData?> LoadAsync(Guid groupOrderId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var group = await dbContext.GroupOrders.AsNoTracking()
            .Where(g => g.Id == groupOrderId)
            .Select(g => new { g.CampaignId, g.OrganiserId, g.RulesSnapshot, g.TemplateItems })
            .FirstOrDefaultAsync(cancellationToken);
        if (group is null)
        {
            return null;
        }

        var people = await PeopleAsync(groupOrderId, cancellationToken);
        var members = people.Where(p => p.Role == GroupMemberRole.Member).Select(p => p.CustomerId).ToList();
        var periodStart = now.AddDays(-group.RulesSnapshot.Eligibility.PeriodDays);
        var history = new GroupHistory(
            await Rewarded(group.CampaignId).CountAsync(g => g.OrganiserId == group.OrganiserId && g.ClosedAt > periodStart, cancellationToken),
            await CountedBeforeAsync(members, cancellationToken),
            await TimesRewardedWithAsync(group.CampaignId, group.OrganiserId, members, cancellationToken),
            await WebJoinsFromOneIpAsync(groupOrderId, group.OrganiserId, cancellationToken));
        return new GroupData(groupOrderId, group.CampaignId, group.RulesSnapshot, group.TemplateItems ?? [], people, history);
    }

    /// <summary>People and items in one statement, so they belong together also when somebody joins or leaves meanwhile.</summary>
    private async Task<IReadOnlyList<GroupPerson>> PeopleAsync(Guid groupOrderId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.GroupOrderMembers.AsNoTracking()
            .Where(m => m.GroupOrderId == groupOrderId && m.Status == GroupMemberStatus.Active)
            .Select(m => new
            {
                m.Id,
                m.CustomerId,
                m.Role,
                m.JoinedVia,
                m.JoinedAt,
                m.JoinDeviceHash,
                Items = dbContext.GroupOrderItems.Where(i => i.MemberId == m.Id).Select(i => new { i.VariantId, i.Quantity, i.AddedAt }).ToList(),
            })
            .AsSingleQuery()
            .ToListAsync(cancellationToken);
        return
        [
            .. rows.OrderBy(m => m.Role == GroupMemberRole.Organiser ? 0 : 1).ThenBy(m => m.JoinedAt).ThenBy(m => m.Id)
                .Select(m => new GroupPerson(
                    m.Id,
                    m.CustomerId,
                    m.Role,
                    m.JoinedVia,
                    m.JoinedAt,
                    m.JoinDeviceHash,
                    [.. m.Items.OrderBy(i => i.AddedAt).ThenBy(i => i.VariantId).Select(i => new GroupItem(i.VariantId, i.Quantity, i.AddedAt))])),
        ];
    }

    /// <summary>D-073: at least one reward, of any beneficiary, instant or credit, that is still alive.</summary>
    private IQueryable<GroupOrder> Rewarded(Guid campaignId) =>
        dbContext.GroupOrders.AsNoTracking().Where(g => g.CampaignId == campaignId
            && dbContext.CampaignRewards.Any(r => r.GroupOrderId == g.Id && r.Status != CampaignRewardStatus.Void && r.Status != CampaignRewardStatus.Reversed));

    /// <summary>In any campaign, whatever happened to the order or the rewards (08 §4.1).</summary>
    private async Task<IReadOnlySet<Guid>> CountedBeforeAsync(List<Guid> customers, CancellationToken cancellationToken) =>
        await (from member in dbContext.GroupOrderMembers.AsNoTracking()
               join grp in dbContext.GroupOrders on member.GroupOrderId equals grp.Id
               where customers.Contains(member.CustomerId) && member.QualificationStatus == QualificationStatus.Qualified && grp.Status == GroupOrderStatus.CheckedOut
               select member.CustomerId)
            .Distinct()
            .ToHashSetAsync(cancellationToken);

    /// <summary>One of the two is the organiser and the other counted as a member, in either direction (D-067).</summary>
    private async Task<IReadOnlyDictionary<Guid, int>> TimesRewardedWithAsync(Guid campaignId, Guid organiserId, List<Guid> customers, CancellationToken cancellationToken) =>
        await (from grp in Rewarded(campaignId)
               join member in dbContext.GroupOrderMembers on grp.Id equals member.GroupOrderId
               where member.Role == GroupMemberRole.Member && member.QualificationStatus == QualificationStatus.Qualified
                   && ((grp.OrganiserId == organiserId && customers.Contains(member.CustomerId))
                       || (member.CustomerId == organiserId && customers.Contains(grp.OrganiserId)))
               group grp by grp.OrganiserId == organiserId ? member.CustomerId : grp.OrganiserId into pair
               select new { Friend = pair.Key, Times = pair.Count() })
            .ToDictionaryAsync(p => p.Friend, p => p.Times, cancellationToken);

    /// <summary>For each active member who joined by web: the joins like it that ended the 10 minutes before, also of people who left since. The most of them.</summary>
    private async Task<int> WebJoinsFromOneIpAsync(Guid groupOrderId, Guid organiserId, CancellationToken cancellationToken)
    {
        var webJoins = dbContext.GroupOrderMembers.AsNoTracking()
            .Where(m => m.Role == GroupMemberRole.Member && m.JoinedVia == JoinChannel.Web && m.JoinIp != null);
        return await webJoins
            .Where(m => m.GroupOrderId == groupOrderId && m.Status == GroupMemberStatus.Active)
            .Select(m => (int?)(from other in webJoins
                                join grp in dbContext.GroupOrders on other.GroupOrderId equals grp.Id
                                where grp.OrganiserId == organiserId && other.JoinIp == m.JoinIp
                                    && other.JoinedAt <= m.JoinedAt && other.JoinedAt > m.JoinedAt.AddMinutes(-WebJoinMinutes)
                                select other).Count())
            .MaxAsync(cancellationToken) ?? 0;
    }
}
