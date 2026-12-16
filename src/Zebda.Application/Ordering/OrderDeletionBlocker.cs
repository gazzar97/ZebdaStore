using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Abstractions;

namespace Zebda.Application.Ordering;

/// <summary>
/// <c>DELETE /me</c> is refused while the customer has an order as payer in <c>Pending</c>, <c>Confirmed</c>,
/// <c>Preparing</c> or <c>OutForDelivery</c> (05 §5). Identity asks it after locking the customer row (P1 F7).
/// </summary>
internal sealed class OrderDeletionBlocker(IOrderRepository orders) : IAccountDeletionBlocker
{
    public Task<bool> IsBlockingAsync(Guid customerId, CancellationToken cancellationToken) => orders.HasOpenOrderAsync(customerId, cancellationToken);
}
