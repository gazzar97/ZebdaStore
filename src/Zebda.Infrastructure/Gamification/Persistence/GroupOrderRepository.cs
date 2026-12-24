using Microsoft.EntityFrameworkCore;
using Zebda.Application.Gamification;
using Zebda.Domain.Gamification.Groups;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Gamification.Persistence;

internal sealed class GroupOrderRepository(ZebdaDbContext dbContext) : IGroupOrderRepository
{
    public void Add(GroupOrder group) => dbContext.GroupOrders.Add(group);

    public async Task<GroupOrder?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Group changes lock the group row inside a transaction.");
        }

        // Read after the lock, so everything the previous holder committed is seen. Every writer takes this lock, so the
        // queries below see one state.
        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM gamification.group_orders WHERE id = {id} FOR UPDATE", cancellationToken);
        return await dbContext.GroupOrders.Include(g => g.Members).Include(g => g.Items).AsSplitQuery().FirstOrDefaultAsync(g => g.Id == id, cancellationToken);
    }

    public Task<Guid?> FindIdByInviteCodeAsync(string inviteCode, CancellationToken cancellationToken) =>
        dbContext.GroupOrders.Where(g => g.InviteCode == inviteCode).Select(g => (Guid?)g.Id).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<OpenMembership>> GetOpenMembershipsAsync(Guid campaignId, Guid customerId, DateTimeOffset now, CancellationToken cancellationToken) =>
        await (from member in dbContext.GroupOrderMembers
               join grp in dbContext.GroupOrders on member.GroupOrderId equals grp.Id
               where member.CustomerId == customerId && member.Status == GroupMemberStatus.Active
                   && grp.CampaignId == campaignId && grp.Status == GroupOrderStatus.Open && grp.ExpiresAt > now
               orderby grp.CreatedAt, grp.Id
               select new OpenMembership(grp.Id, member.Role))
            .ToListAsync(cancellationToken);

    public Task<Guid?> FindOverdueOwnGroupAsync(Guid campaignId, Guid organiserId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.GroupOrders
            .Where(g => g.OrganiserId == organiserId && g.CampaignId == campaignId && g.Status == GroupOrderStatus.Open && g.ExpiresAt <= now)
            .Select(g => (Guid?)g.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> OrganisesOpenGroupAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.GroupOrders.AnyAsync(g => g.OrganiserId == customerId && g.Status == GroupOrderStatus.Open && g.ExpiresAt > now, cancellationToken);
}

internal sealed class GamificationEventLog(ZebdaDbContext dbContext) : IGamificationEventLog
{
    public void Add(GamificationEvent gamificationEvent) => dbContext.GamificationEvents.Add(gamificationEvent);
}
