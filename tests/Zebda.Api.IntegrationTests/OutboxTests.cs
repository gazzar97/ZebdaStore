using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Infrastructure.Persistence;
using Zebda.Infrastructure.Platform;

namespace Zebda.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public class OutboxTests(ZebdaApiFactory factory)
{
    private const int MaxAttempts = 10;

    [Fact]
    public async Task EnqueuedEvent_IsDispatchedOnce_AndMarkedProcessed()
    {
        var marker = Guid.CreateVersion7();
        var messageId = await EnqueueAsync(new RecordedEvent(marker, "مرحبا"));

        await ProcessAsync();
        await ProcessAsync();

        factory.Events.CallsFor(marker).ShouldBe(1);
        var row = await LoadAsync(messageId);
        row.ProcessedAt.ShouldNotBeNull();
        row.Attempts.ShouldBe(0);
        row.LastError.ShouldBeNull();
        row.Type.ShouldBe(typeof(RecordedEvent).FullName);
    }

    [Fact]
    public async Task ThrowingHandler_IncrementsAttempts_AndStoresLastError()
    {
        var marker = Guid.CreateVersion7();
        var messageId = await EnqueueAsync(new FailingEvent(marker));

        await ProcessAsync();

        var row = await LoadAsync(messageId);
        row.ProcessedAt.ShouldBeNull();
        row.Attempts.ShouldBe(1);
        row.LastError!.ShouldContain($"handler failed for {marker}");
    }

    [Fact]
    public async Task RowAtMaxAttempts_IsNoLongerPickedUp()
    {
        var marker = Guid.CreateVersion7();
        var messageId = Guid.CreateVersion7();
        await using (var db = factory.CreateDbContext())
        {
            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = messageId,
                Type = typeof(RecordedEvent).FullName!,
                Payload = $$"""{"marker":"{{marker}}","text":"x"}""",
                OccurredAt = DateTimeOffset.UtcNow,
                Attempts = MaxAttempts,
                LastError = "previous failure",
            });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await ProcessAsync();

        factory.Events.CallsFor(marker).ShouldBe(0);
        var row = await LoadAsync(messageId);
        row.ProcessedAt.ShouldBeNull();
        row.Attempts.ShouldBe(MaxAttempts);
    }

    [Fact]
    public async Task UnknownEventType_IsRecordedAsFailure()
    {
        var messageId = Guid.CreateVersion7();
        await using (var db = factory.CreateDbContext())
        {
            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = messageId,
                Type = "Zebda.Unknown.Event",
                Payload = "{}",
                OccurredAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await ProcessAsync();

        var row = await LoadAsync(messageId);
        row.Attempts.ShouldBe(1);
        row.LastError!.ShouldContain("Unknown domain event type");
    }

    private async Task<Guid> EnqueueAsync(Zebda.Domain.Common.IDomainEvent domainEvent)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ZebdaDbContext>();
        scope.ServiceProvider.GetRequiredService<IOutbox>().Enqueue(domainEvent);
        var id = db.ChangeTracker.Entries<OutboxMessage>().Single().Entity.Id;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return id;
    }

    private async Task ProcessAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessBatchAsync(TestContext.Current.CancellationToken);
    }

    private async Task<OutboxMessage> LoadAsync(Guid id)
    {
        await using var db = factory.CreateDbContext();
        return await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == id, TestContext.Current.CancellationToken);
    }
}
