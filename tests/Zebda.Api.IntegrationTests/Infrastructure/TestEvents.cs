using System.Collections.Concurrent;
using Zebda.Application.Abstractions;
using Zebda.Domain.Common;

namespace Zebda.Api.IntegrationTests.Infrastructure;

public sealed record RecordedEvent(Guid Marker, string Text) : IDomainEvent;

public sealed record FailingEvent(Guid Marker) : IDomainEvent;

public sealed class EventRecorder
{
    private readonly ConcurrentDictionary<Guid, int> _calls = new();

    public void Record(Guid marker) => _calls.AddOrUpdate(marker, 1, (_, count) => count + 1);

    public int CallsFor(Guid marker) => _calls.TryGetValue(marker, out var count) ? count : 0;
}

public sealed class RecordingHandler(EventRecorder recorder) : IDomainEventHandler<RecordedEvent>
{
    public Task HandleAsync(RecordedEvent domainEvent, CancellationToken cancellationToken)
    {
        recorder.Record(domainEvent.Marker);
        return Task.CompletedTask;
    }
}

public sealed class FailingHandler : IDomainEventHandler<FailingEvent>
{
    public Task HandleAsync(FailingEvent domainEvent, CancellationToken cancellationToken) =>
        throw new InvalidOperationException($"handler failed for {domainEvent.Marker}");
}
