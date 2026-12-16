using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Abstractions;

namespace Zebda.Application.Ordering.Handlers;

/// <summary>
/// <c>CustomerAnonymized</c> → the 05 §3.5 rewrite of the customer's order snapshots («عميل محذوف», tombstone phone,
/// address reduced to governorate and area, no notes). One conditional statement; idempotent.
/// </summary>
internal sealed class OrderingAnonymizationHandler(IOrderRepository orders) : IDomainEventHandler<CustomerAnonymized>
{
    public Task HandleAsync(CustomerAnonymized domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return orders.AnonymizeCustomerAsync(
            domainEvent.CustomerId,
            CustomerAnonymized.DeletedName,
            CustomerAnonymized.TombstonePhone(domainEvent.CustomerId),
            cancellationToken);
    }
}
