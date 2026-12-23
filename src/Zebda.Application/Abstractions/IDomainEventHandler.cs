using Zebda.Domain.Common;

namespace Zebda.Application.Abstractions;

/// <summary>
/// Reacts to a domain event dispatched from the outbox. Each handler runs in its own scope (own unit of work), outside
/// any transaction. It must be idempotent: when any handler of the event fails, all of them run again later. Events may
/// arrive out of order, because a failed one waits before its next try.
/// </summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
