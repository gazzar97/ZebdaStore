using Hangfire;
using Hangfire.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Infrastructure.Notifications;

namespace Zebda.Api.IntegrationTests.Notifications;

/// <summary>P4 Part B AC 6: notifications older than <c>Notifications:RetentionDays</c> are purged daily (05 §3.8).</summary>
[Collection(ApiCollection.Name)]
public class PurgeNotificationsJobTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Guid> InsertAsync(DateTimeOffset createdAt, bool read = false)
    {
        var id = Guid.CreateVersion7();
        var customerId = Guid.CreateVersion7();
        var readAt = read ? $"'{createdAt.AddHours(1):O}'" : "NULL";
        await factory.ExecuteAsync(
            $$"""
            INSERT INTO notifications.notifications (id, customer_id, type, title, body, data, dedupe_key, read_at, push_status, created_at)
            VALUES ('{{id}}', '{{customerId}}', 'OrderStatus', 'تحديث طلبك ZB-1', 'بنجهز طلبك دلوقتي', '{"deepLink": "/orders"}',
                    'purge-probe:{{id}}', {{readAt}}, 'Sent', '{{createdAt:O}}')
            """);
        return id;
    }

    private async Task<List<Guid>> RemainingAsync(params Guid[] ids) =>
        await factory.QueryAsync(
            $"SELECT id FROM notifications.notifications WHERE id IN ({string.Join(", ", ids.Select(i => $"'{i}'"))})",
            r => r.GetGuid(0));

    [Fact]
    public async Task Job_DeletesOnlyRowsOlderThanTheDefaultRetention()
    {
        var now = factory.Clock.GetUtcNow();
        var old = await InsertAsync(now.AddDays(-90).AddMinutes(-5));
        var oldRead = await InsertAsync(now.AddDays(-200), read: true);
        var recent = await InsertAsync(now.AddDays(-90).AddMinutes(5));
        var fresh = await InsertAsync(now.AddMinutes(-1));

        int deleted;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<IOptions<NotificationsOptions>>().Value.RetentionDays.ShouldBe(90);
            deleted = await scope.ServiceProvider.GetRequiredService<PurgeNotificationsJob>().RunAsync(Ct);
        }

        // Earlier tests may have left old rows too; only this test's rows are asserted exactly.
        deleted.ShouldBeGreaterThanOrEqualTo(2);
        (await RemainingAsync(old, oldRead, recent, fresh)).ShouldBe([recent, fresh], ignoreOrder: true);
    }

    [Fact]
    public async Task Job_UsesTheConfiguredRetentionDays()
    {
        var now = factory.Clock.GetUtcNow();
        var eightDays = await InsertAsync(now.AddDays(-8));
        var sixDays = await InsertAsync(now.AddDays(-6));

        await using var db = factory.CreateDbContext();
        var job = new PurgeNotificationsJob(
            db, factory.Clock, Options.Create(new NotificationsOptions { RetentionDays = 7 }), NullLogger<PurgeNotificationsJob>.Instance);
        await job.RunAsync(Ct);

        (await RemainingAsync(eightDays, sixDays)).ShouldBe([sixDays]);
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
            if (jobs.Any(j => j.Id == PurgeNotificationsJob.JobId))
            {
                break;
            }

            await Task.Delay(200, Ct);
        }
        while (DateTime.UtcNow < deadline);

        PurgeNotificationsJob.JobId.ShouldBe("notifications.purge-notifications");
        jobs.Where(j => j.Id == PurgeNotificationsJob.JobId).ShouldHaveSingleItem().Cron.ShouldBe(Cron.Daily());
    }
}
