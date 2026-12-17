using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Notifications.Abstractions;

namespace Zebda.Application.Notifications.Handlers;

/// <summary><c>CustomerAnonymized</c> → the customer's notifications are deleted (05 §3.8, §5). One statement; idempotent.</summary>
internal sealed class NotificationsAnonymizationHandler(INotificationRepository notifications) : IDomainEventHandler<CustomerAnonymized>
{
    public Task HandleAsync(CustomerAnonymized domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return notifications.DeleteForCustomerAsync(domainEvent.CustomerId, cancellationToken);
    }
}
