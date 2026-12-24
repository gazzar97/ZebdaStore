using Zebda.Application.Abstractions;
using Zebda.Application.Cart.Contracts;
using Zebda.Application.Catalog.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>
/// Stock, <c>maxPerOrder</c>, the spend limit and the line limit are checked only when the caller's own quantity grows, so a problem
/// line can always be lowered or removed.
/// </summary>
internal sealed class SetGroupItemHandler(
    IUnitOfWork unitOfWork,
    GroupLocker locker,
    ICatalogVariantReader catalog,
    IOrderLineEvaluator lineEvaluator,
    IGamificationEventLog events) : ICommandHandler<SetGroupItemCommand, Result>
{
    public async Task<Result> HandleAsync(SetGroupItemCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var locked = await locker.LockGroupAsync(command.GroupOrderId, command.CustomerId, organiserOnly: false, cancellationToken);
        if (locked.IsFailure)
        {
            return locked.Error;
        }

        var (group, caller, now) = locked.Value;
        var (variantId, quantity) = (command.VariantId, command.Quantity);
        if (quantity is < GroupOrder.MinQuantity or > GroupOrder.MaxQuantity)
        {
            return GroupErrors.QuantityOutOfRange;
        }

        // The other lines of the caller are needed for the spend limit.
        var own = group.Items.Where(i => i.MemberId == caller.Id).ToDictionary(i => i.VariantId, i => i.Quantity);
        var current = own.GetValueOrDefault(variantId);
        var snapshots = (await catalog.GetSnapshotsAsync([.. own.Keys.Append(variantId).Distinct()], now, cancellationToken)).ToDictionary(s => s.VariantId);
        if (!snapshots.TryGetValue(variantId, out var snapshot))
        {
            return GamificationErrors.NotFound;
        }

        if (quantity == current)
        {
            return Result.Success();
        }

        if (quantity > current)
        {
            var total = group.Items.Where(i => i.VariantId == variantId).Sum(i => i.Quantity) - current + quantity;
            if (lineEvaluator.CheckIncrease(total, snapshot) is { } refused)
            {
                return refused;
            }

            own[variantId] = quantity;
            if (caller.Role == GroupMemberRole.Member && group.RulesSnapshot.Group.MaxMemberSubtotal is { } limit && Subtotal(own, snapshots) > limit)
            {
                return GroupErrors.MemberSpendLimit;
            }
        }

        var set = group.SetItem(caller.Id, variantId, quantity, now);
        if (set.IsFailure)
        {
            return set;
        }

        events.Add(GroupEvents.ItemsChanged(group, caller, variantId, current, quantity, GroupActor.Member, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>All lines, also those with an issue, because they can become available again. A variant the catalogue no longer knows has no price.</summary>
    private static long Subtotal(Dictionary<Guid, int> lines, Dictionary<Guid, CatalogVariantSnapshot> snapshots) =>
        lines.Sum(l => snapshots.TryGetValue(l.Key, out var s) ? (s.ActiveSalePrice ?? s.UnitPrice) * l.Value : 0);
}

/// <summary>Idempotent; needs no product, so a line of a deleted one can go too.</summary>
internal sealed class RemoveGroupItemHandler(IUnitOfWork unitOfWork, GroupLocker locker, IGamificationEventLog events)
    : ICommandHandler<RemoveGroupItemCommand, Result>
{
    public async Task<Result> HandleAsync(RemoveGroupItemCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var locked = await locker.LockGroupAsync(command.GroupOrderId, command.CustomerId, organiserOnly: false, cancellationToken);
        if (locked.IsFailure)
        {
            return locked.Error;
        }

        if (GroupItemRemoval.Remove(locked.Value, locked.Value.Caller, command.VariantId, events))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Result.Success();
    }
}

/// <summary>Unknown member → <c>common.not_found</c>; idempotent for the line.</summary>
internal sealed class RemoveGroupMemberItemHandler(IUnitOfWork unitOfWork, GroupLocker locker, IGamificationEventLog events)
    : ICommandHandler<RemoveGroupMemberItemCommand, Result>
{
    public async Task<Result> HandleAsync(RemoveGroupMemberItemCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var locked = await locker.LockGroupAsync(command.GroupOrderId, command.CustomerId, organiserOnly: true, cancellationToken);
        if (locked.IsFailure)
        {
            return locked.Error;
        }

        if (locked.Value.Group.FindMember(command.MemberId) is not { } member)
        {
            return GamificationErrors.NotFound;
        }

        if (GroupItemRemoval.Remove(locked.Value, member, command.VariantId, events))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Result.Success();
    }
}

internal static class GroupItemRemoval
{
    /// <returns><c>false</c> when there was no such line, so there is nothing to save.</returns>
    public static bool Remove(LockedGroup locked, GroupOrderMember owner, Guid variantId, IGamificationEventLog events)
    {
        var (group, caller, now) = locked;
        var from = group.FindItem(owner.Id, variantId)?.Quantity ?? 0;
        var isOther = owner.Id != caller.Id;
        if (!group.RemoveItem(owner.Id, variantId, now, byOrganiser: isOther))
        {
            return false;
        }

        events.Add(GroupEvents.ItemsChanged(group, owner, variantId, from, to: 0, isOther ? GroupActor.Organiser : GroupActor.Member, now));
        return true;
    }
}
