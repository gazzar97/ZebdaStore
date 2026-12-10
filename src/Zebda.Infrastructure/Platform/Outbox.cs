using System.Text.Json;
using Zebda.Application.Abstractions;
using Zebda.Domain.Common;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform;

/// <summary>Adds outbox rows to the current <see cref="ZebdaDbContext"/>, so they commit with the business change.</summary>
internal sealed class Outbox(ZebdaDbContext dbContext, TimeProvider timeProvider) : IOutbox
{
    public void Enqueue(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var eventType = domainEvent.GetType();
        dbContext.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = DomainEventTypeRegistry.GetName(eventType),
            Payload = JsonSerializer.Serialize(domainEvent, eventType, OutboxJson.Options),
            OccurredAt = timeProvider.GetUtcNow(),
        });
    }
}
