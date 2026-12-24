using Zebda.Application.Cart.Contracts;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>
/// The only way to <c>Expired</c> and <c>Cancelled</c>: the organiser's items go back to the cart, the items of the others are
/// deleted (08 §2). <b>Caller's transaction</b>, with the group row already locked; saved by the caller.
/// </summary>
internal sealed class GroupCloser(ICartTransfer cart, IGamificationEventLog events)
{
    public async Task ExpireAsync(GroupOrder group, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await CloseAsync(group, GroupOrderStatus.Expired, now, cancellationToken);
        events.Add(GroupEvents.Expired(group, now));
    }

    public async Task CancelAsync(GroupOrder group, GroupActor by, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await CloseAsync(group, GroupOrderStatus.Cancelled, now, cancellationToken);
        events.Add(GroupEvents.Cancelled(group, by, now));
    }

    private Task CloseAsync(GroupOrder group, GroupOrderStatus status, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var returned = group.Close(status, now);
        return cart.PutBackAsync(group.OrganiserId, [.. returned.Select(i => new CartTransferLine(i.VariantId, i.Quantity, i.AddedAt))], cancellationToken);
    }
}
