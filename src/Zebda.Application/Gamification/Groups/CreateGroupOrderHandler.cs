using Zebda.Application.Abstractions;
using Zebda.Application.Cart.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>Locks: the customer, then an own overdue group of the campaign, then the cart (05 §4 rule 9).</summary>
internal sealed class CreateGroupOrderHandler(
    IUnitOfWork unitOfWork,
    GroupLocker locker,
    ICampaignRepository campaigns,
    IGroupOrderRepository groups,
    ICartTransfer cart,
    GroupCloser closer,
    JoinFactsReader joinFacts,
    IInviteCodeGenerator codes,
    IGamificationEventLog events) : ICommandHandler<CreateGroupOrderCommand, Result<Guid>>
{
    internal const int MaxCodeAttempts = 5;

    public async Task<Result<Guid>> HandleAsync(CreateGroupOrderCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var customer = await locker.LockCustomerAsync(command.CustomerId, cancellationToken);
        if (customer.IsFailure)
        {
            return customer.Error;
        }

        var now = locker.Now;
        var campaign = await campaigns.GetByIdAsync(command.CampaignId, cancellationToken);
        if (campaign is null || !campaign.IsLive(now))
        {
            return GroupErrors.CampaignNotActive;
        }

        var memberships = await groups.GetOpenMembershipsAsync(campaign.Id, command.CustomerId, now, cancellationToken);
        if (memberships.FirstOrDefault(m => m.Role == GroupMemberRole.Organiser) is { } own)
        {
            return GroupErrors.AlreadyOpen.WithExtension(GroupErrors.GroupOrderIdExtension, own.GroupOrderId);
        }

        if (memberships.Count > 0)
        {
            return GroupErrors.MemberOfOtherGroup.WithExtension(GroupErrors.GroupOrderIdExtension, memberships[0].GroupOrderId);
        }

        await CloseOverdueGroupAsync(campaign.Id, command.CustomerId, now, cancellationToken);

        var lines = await cart.TakeAllAsync(command.CustomerId, cancellationToken);
        if (lines.Count == 0)
        {
            return GroupErrors.CartEmpty;
        }

        var group = GroupOrder.Create(
            campaign,
            command.CustomerId,
            await joinFacts.ReadAsync(command.CustomerId, command.SessionId, command.Ip, cancellationToken),
            await NewCodeAsync(cancellationToken),
            [.. lines.Select(l => new GroupItem(l.VariantId, l.Quantity, l.AddedAt))],
            now);
        groups.Add(group);
        events.Add(GroupEvents.Created(group, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return group.Id;
    }

    /// <summary>
    /// The job closes a group some time after its end, and until then the row blocks a new one. Saved before the new group is added,
    /// because the database allows only one <c>Open</c> row. The items are then in the cart and move into the new group.
    /// </summary>
    private async Task CloseOverdueGroupAsync(Guid campaignId, Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await groups.FindOverdueOwnGroupAsync(campaignId, customerId, now, cancellationToken) is not { } overdueId)
        {
            return;
        }

        // The job may have closed it while this command waited for the lock.
        if (await groups.GetForUpdateAsync(overdueId, cancellationToken) is { Status: GroupOrderStatus.Open } overdue)
        {
            await closer.ExpireAsync(overdue, now, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task<string> NewCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < MaxCodeAttempts; attempt++)
        {
            var code = codes.Generate();
            if (await groups.FindIdByInviteCodeAsync(code, cancellationToken) is null)
            {
                return code;
            }
        }

        throw new InvalidOperationException($"No free invite code in {MaxCodeAttempts} attempts.");
    }
}
