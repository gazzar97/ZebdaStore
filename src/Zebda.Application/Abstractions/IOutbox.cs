using Zebda.Domain.Common;

namespace Zebda.Application.Abstractions;

/// <summary>
/// Records a domain event in the transactional outbox. The row is saved with the current unit of work,
/// so the event is published only if the business change commits.
/// </summary>
public interface IOutbox
{
    void Enqueue(IDomainEvent domainEvent);
}
