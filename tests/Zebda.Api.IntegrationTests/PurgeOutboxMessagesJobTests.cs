using Hangfire;
using Hangfire.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Infrastructure.Platform;

namespace Zebda.Api.IntegrationTests;

/// <summary>P3 AC 18 (F8, D-047): processed outbox rows older than <c>Outbox:ProcessedRetentionDays</c> (30) are purged daily.</summary>
[Collection(ApiCollection.Name)]
public class PurgeOutboxMessagesJobTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Job_DeletesOnlyRowsProcessedBeforeTheRetention()
    {
        var now = DateTimeOffset.UtcNow;
        var old = Message(now.AddDays(-40), now.AddDays(-31));
        var recent = Message(now.AddDays(-30), now.AddDays(-29));
        var unprocessed = Message(now.AddDays(-60), null);
        await using (var db = factory.CreateDbContext())
        {
            // Earlier tests may have left old processed rows; only the rows of this test are asserted below.
            await db.OutboxMessages.Where(m => m.ProcessedAt != null && m.ProcessedAt < now.AddDays(-30)).ExecuteDeleteAsync(Ct);
            db.OutboxMessages.AddRange(old, recent, unprocessed);
            await db.SaveChangesAsync(Ct);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            (await scope.ServiceProvider.GetRequiredService<PurgeOutboxMessagesJob>().RunAsync(Ct)).ShouldBe(1);
        }

        await using var check = factory.CreateDbContext();
        var ids = new[] { old.Id, recent.Id, unprocessed.Id };
        var remaining = await check.OutboxMessages.AsNoTracking().Where(m => ids.Contains(m.Id)).Select(m => m.Id).ToListAsync(Ct);
        remaining.ShouldBe([recent.Id, unprocessed.Id], ignoreOrder: true);
    }

    [Fact]
    public async Task Job_IsRegisteredDaily()
    {
        var storage = factory.Services.GetRequiredService<JobStorage>();
        var deadline = DateTime.UtcNow.AddSeconds(20);
        List<RecurringJobDto> jobs;
        do
        {
            using var connection = storage.GetConnection();
            jobs = connection.GetRecurringJobs();
            if (jobs.Any(j => j.Id == PurgeOutboxMessagesJob.JobId))
            {
                break;
            }

            await Task.Delay(200, Ct);
        }
        while (DateTime.UtcNow < deadline);

        PurgeOutboxMessagesJob.JobId.ShouldBe("platform.purge-outbox-messages");
        jobs.Where(j => j.Id == PurgeOutboxMessagesJob.JobId).ShouldHaveSingleItem().Cron.ShouldBe(Cron.Daily());
    }

    private static OutboxMessage Message(DateTimeOffset occurredAt, DateTimeOffset? processedAt) => new()
    {
        Id = Guid.CreateVersion7(),
        Type = "Zebda.Tests.PurgeProbe",
        Payload = "{}",
        OccurredAt = occurredAt,
        ProcessedAt = processedAt,
        Attempts = processedAt is null ? 10 : 1,
    };
}
