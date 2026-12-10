using Zebda.Domain.Common;

namespace Zebda.Application.Abstractions;

/// <summary>Reacts to a domain event dispatched from the outbox. Handlers must be idempotent.</summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
