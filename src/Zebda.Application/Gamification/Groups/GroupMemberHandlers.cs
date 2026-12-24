using Zebda.Application.Abstractions;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>The member may join again, as the last one and without the items (D-072).</summary>
internal sealed class LeaveGroupOrderHandler(IUnitOfWork unitOfWork, GroupLocker locker, IGamificationEventLog events)
    : ICommandHandler<LeaveGroupOrderCommand, Result>
{
    public async Task<Result> HandleAsync(LeaveGroupOrderCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var locked = await locker.LockGroupAsync(command.GroupOrderId, command.CustomerId, organiserOnly: false, cancellationToken);
        if (locked.IsFailure)
        {
            return locked.Error;
        }

        var (group, caller, now) = locked.Value;
        if (caller.Role == GroupMemberRole.Organiser)
        {
            return GroupErrors.OrganiserCannotLeave;
        }

        var lines = group.Items.Count(i => i.MemberId == caller.Id);
        group.Leave(caller.Id, now);
        events.Add(GroupEvents.Left(group, caller, lines, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>
/// By the organiser. A person who has already left or was removed stays as is: who left by choice may come back.
/// </summary>
internal sealed class RemoveGroupMemberHandler(IUnitOfWork unitOfWork, GroupLocker locker, IGamificationEventLog events)
    : ICommandHandler<RemoveGroupMemberCommand, Result>
{
    public async Task<Result> HandleAsync(RemoveGroupMemberCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var locked = await locker.LockGroupAsync(command.GroupOrderId, command.CustomerId, organiserOnly: true, cancellationToken);
        if (locked.IsFailure)
        {
            return locked.Error;
        }

        var (group, _, now) = locked.Value;
        if (group.FindMember(command.MemberId) is not { Role: GroupMemberRole.Member } member)
        {
            return GamificationErrors.NotFound;
        }

        if (member.Status != GroupMemberStatus.Active)
        {
            return Result.Success();
        }

        var lines = group.Items.Count(i => i.MemberId == member.Id);
        group.Remove(member.Id, now);
        events.Add(GroupEvents.Removed(group, member, lines, now));
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}

/// <summary>By the organiser. Locks: the group, then the organiser's cart.</summary>
internal sealed class CancelGroupOrderHandler(IUnitOfWork unitOfWork, GroupLocker locker, GroupCloser closer) : ICommandHandler<CancelGroupOrderCommand, Result>
{
    public async Task<Result> HandleAsync(CancelGroupOrderCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var locked = await locker.LockGroupAsync(command.GroupOrderId, command.CustomerId, organiserOnly: true, cancellationToken);
        if (locked.IsFailure)
        {
            return locked.Error;
        }

        await closer.CancelAsync(locked.Value.Group, GroupActor.Organiser, locked.Value.Now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
