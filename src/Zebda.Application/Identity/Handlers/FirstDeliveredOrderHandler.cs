using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Application.Ordering.Contracts;

namespace Zebda.Application.Identity.Handlers;

/// <summary>
/// <c>OrderDelivered</c> → <c>customers.first_delivered_order_at</c> when still null (05 §3.1); one conditional
/// update, idempotent, never cleared by a later return.
/// </summary>
internal sealed class FirstDeliveredOrderHandler(ICustomerRepository customers) : IDomainEventHandler<OrderDelivered>
{
    public Task HandleAsync(OrderDelivered domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return customers.SetFirstDeliveredOrderAtAsync(domainEvent.CustomerId, domainEvent.DeliveredAt, cancellationToken);
    }
}
