using Zebda.Application.Identity.Contracts;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <param name="Now">The one moment of the command, taken after the lock: a request that waited past the end finds the group expired.</param>
internal sealed record LockedGroup(GroupOrder Group, GroupOrderMember Caller, DateTimeOffset Now);

/// <summary>The locks and first checks the group commands share. <b>Caller's transaction</b>.</summary>
internal sealed class GroupLocker(IGroupOrderRepository groups, ICustomerLock customers, TimeProvider timeProvider)
{
    /// <summary>The moment as it will be stored, so it equals what is read back.</summary>
    public DateTimeOffset Now => UtcTime.ToStored(timeProvider.GetUtcNow());

    /// <summary>The first lock of create and join: one customer's groups change one after the other, and never together with <c>DELETE /me</c>.</summary>
    public async Task<Result> LockCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
        await customers.LockAsync(customerId, cancellationToken) switch
        {
            CustomerAccountStatus.Active => Result.Success(),
            CustomerAccountStatus.Blocked => GroupErrors.CustomerBlocked,
            _ => GroupErrors.Unauthorized,
        };

    /// <summary>
    /// <c>group.not_found</c> (also when the caller is not in the group) → <c>group.not_organiser</c> → <c>group.closed</c> or
    /// <c>group.expired</c>.
    /// </summary>
    public async Task<Result<LockedGroup>> LockGroupAsync(Guid groupOrderId, Guid customerId, bool organiserOnly, CancellationToken cancellationToken)
    {
        var group = await groups.GetForUpdateAsync(groupOrderId, cancellationToken);
        if (group?.ActiveMember(customerId) is not { } caller)
        {
            return GroupErrors.NotFound;
        }

        if (organiserOnly && caller.Role != GroupMemberRole.Organiser)
        {
            return GroupErrors.NotOrganiser;
        }

        var now = Now;
        var open = group.CheckOpen(now);
        return open.IsFailure ? open.Error : new LockedGroup(group, caller, now);
    }
}
