using Zebda.Application.Identity.Contracts;

namespace Zebda.Application.Gamification.Groups;

/// <summary>
/// <c>DELETE /me</c> is refused while the customer organises an open group. Identity asks it after locking the customer row (P1 F7),
/// which create locks too. A friend can delete the account and then no longer counts (D-074).
/// </summary>
internal sealed class GroupDeletionBlocker(IGroupOrderRepository groups, TimeProvider timeProvider) : IAccountDeletionBlocker
{
    public Task<bool> IsBlockingAsync(Guid customerId, CancellationToken cancellationToken) =>
        groups.OrganisesOpenGroupAsync(customerId, timeProvider.GetUtcNow(), cancellationToken);
}
