using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Events;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Infrastructure.Platform;

namespace Zebda.Api.IntegrationTests;

/// <summary>P5 A4a AC 11: one error while the outbox holds messages it gave up on (<c>Outbox:MaxAttempts</c> = 10).</summary>
[Collection(ApiCollection.Name)]
public class ReportFailedOutboxJobTests(ZebdaApiFactory factory)
{
    private static readonly DateTimeOffset Oldest = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Job_ReportsOnlyMessagesThatGaveUp_WithoutTheirPayload()
    {
        // Unprocessed rows of earlier tests, as OutboxHarness removes them.
        await factory.ExecuteAsync("DELETE FROM platform.outbox_messages WHERE processed_at IS NULL");
        await AddAsync(Message("Probe.Retried", attempts: 9), Message("Probe.New", attempts: 0), Message("Probe.Done", attempts: 10, processed: true));
        (await RunAsync()).ShouldBeEmpty();

        await AddAsync(
            Message("Probe.B", attempts: 10, Oldest.AddDays(1)), Message("Probe.A", attempts: 11, Oldest), Message("Probe.B", attempts: 10, Oldest.AddDays(2)));
        try
        {
            foreach (var log in new[] { await RunAsync(), await RunAsync() }.Select(l => l.ShouldHaveSingleItem()))
            {
                log.Properties["Count"].ToString().ShouldBe("3");
                log.Properties["EventTypes"].ToString().ShouldBe("\"Probe.A: 1, Probe.B: 2\"");
                ((ScalarValue)log.Properties["OldestOccurredAt"]).Value.ShouldBe(Oldest);
                log.RenderMessage().ShouldNotContain("secret");
            }

            await factory.ExecuteAsync("UPDATE platform.outbox_messages SET processed_at = now() WHERE type IN ('Probe.A', 'Probe.B')");
            (await RunAsync()).ShouldBeEmpty();
        }
        finally
        {
            await factory.ExecuteAsync("DELETE FROM platform.outbox_messages WHERE type LIKE 'Probe.%'");
        }
    }

    private async Task<List<LogEvent>> RunAsync()
    {
        var earlier = factory.Logs.Events.Count;
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReportFailedOutboxJob>().RunAsync(Ct);
        return [.. factory.Logs.Events.Skip(earlier).Where(e => e.Level >= LogEventLevel.Error)];
    }

    private async Task AddAsync(params OutboxMessage[] messages)
    {
        await using var db = factory.CreateDbContext();
        db.OutboxMessages.AddRange(messages);
        await db.SaveChangesAsync(Ct);
    }

    private static OutboxMessage Message(string type, int attempts, DateTimeOffset? occurredAt = null, bool processed = false) => new()
    {
        Id = Guid.CreateVersion7(),
        Type = type,
        Payload = """{"value":"secret"}""",
        OccurredAt = occurredAt ?? Oldest.AddDays(-30),
        ProcessedAt = processed ? DateTimeOffset.UtcNow : null,
        Attempts = attempts,
    };
}
