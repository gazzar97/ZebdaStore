namespace Zebda.Domain.Common;

/// <summary>Marker for domain events. Events are persisted to the outbox and dispatched after commit.</summary>
public interface IDomainEvent;
