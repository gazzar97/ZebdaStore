using Zebda.Application.Abstractions;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>Locks: the customer, then the group. The campaign is not asked: an open group stays open when it is paused or ended (08 §2).</summary>
internal sealed class JoinGroupOrderHandler(
    IUnitOfWork unitOfWork,
    GroupLocker locker,
    IGroupOrderRepository groups,
    JoinFactsReader joinFacts,
    IGamificationEventLog events) : ICommandHandler<JoinGroupOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> HandleAsync(JoinGroupOrderCommand command, CancellationToken cancellationToken)
    {
        if (InviteCode.Normalize(command.Code) is not { } code)
        {
            return GroupErrors.NotFound;
        }

        var customerId = command.CustomerId;
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var customer = await locker.LockCustomerAsync(customerId, cancellationToken);
        if (customer.IsFailure)
        {
            return customer.Error;
        }

        if (await groups.FindIdByInviteCodeAsync(code, cancellationToken) is not { } groupId
            || await groups.GetForUpdateAsync(groupId, cancellationToken) is not { } group)
        {
            return GroupErrors.NotFound;
        }

        var now = locker.Now;
        var allowed = group.CheckJoin(customerId, now);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        // The customer is not active in this group, so every group found is another one.
        var others = await groups.GetOpenMembershipsAsync(group.CampaignId, customerId, now, cancellationToken);
        if (others.Count > 0)
        {
            return GroupErrors.MemberOfOtherGroup.WithExtension(GroupErrors.GroupOrderIdExtension, others[0].GroupOrderId);
        }

        var rejoined = group.Members.Any(m => m.CustomerId == customerId);
        var facts = await joinFacts.ReadAsync(customerId, command.SessionId, command.Ip, cancellationToken);
        var joined = group.Join(customerId, facts, now);
        if (joined.IsFailure)
        {
            return joined.Error;
        }

        events.Add(GroupEvents.Joined(group, group.ActiveMember(customerId)!, rejoined, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return group.Id;
    }
}
