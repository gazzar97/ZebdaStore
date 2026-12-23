using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Infrastructure.Persistence;
using Zebda.Infrastructure.Platform;

namespace Zebda.Api.IntegrationTests;

/// <summary>P5 A2: one transaction per message, one scope per handler, delayed retries. Time is frozen, never waited for.</summary>
[Collection(ApiCollection.Name)]
public class OutboxIsolationTests(ZebdaApiFactory factory)
{
    private const string BeforeThisMigration = "20261222165615_AddRewards";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(3, 40)]
    [InlineData(6, 320)]
    [InlineData(7, 640)]
    [InlineData(8, 900)]
    [InlineData(9, 900)]
    [InlineData(1000, 900)]
    public void Delay_DoublesUpToFifteenMinutes(int failedAttempts, int expectedSeconds) =>
        OutboxRetrySchedule.DelayAfter(failedAttempts).ShouldBe(TimeSpan.FromSeconds(expectedSeconds));

    // AC 1
    [Fact]
    public async Task FailingHandler_DoesNotStopTheNext_AndTheMessageIsRetriedAfterTheDelay()
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        outbox.Script.First = (_, _, _) => throw new InvalidOperationException("first is broken");
        outbox.Script.Second = CommitEffect("second");
        var id = await outbox.EnqueueAsync();
        var failedAt = outbox.Clock.GetUtcNow();

        (await outbox.ProcessAsync()).ShouldBe(1);

        (await outbox.CountEffectsAsync("second", id)).ShouldBe(1);
        var row = await outbox.LoadAsync(id);
        row.ProcessedAt.ShouldBeNull();
        row.Attempts.ShouldBe(1);
        row.NextAttemptAt.ShouldBe(failedAt.AddSeconds(10));
        row.LastError.ShouldBe("FirstProbeHandler: System.InvalidOperationException: first is broken");

        outbox.Script.First = (_, _, _) => Task.CompletedTask;
        outbox.Clock.Advance(TimeSpan.FromSeconds(9.999));
        (await outbox.ProcessAsync()).ShouldBe(0);
        outbox.Script.CallsOf("First", id).ShouldBe(1);

        outbox.Clock.Advance(TimeSpan.FromSeconds(0.001));
        (await outbox.ProcessAsync()).ShouldBe(1);

        outbox.Script.CallsOf("First", id).ShouldBe(2);
        outbox.Script.CallsOf("Second", id).ShouldBe(2);
        row = await outbox.LoadAsync(id);
        row.ProcessedAt.ShouldBe(failedAt.AddSeconds(10));
        row.Attempts.ShouldBe(1);
        row.NextAttemptAt.ShouldBeNull();
        row.LastError.ShouldBeNull();
    }

    [Fact]
    public async Task EveryFailure_IsKeptInLastError_EvenWhenTheFirstIsLong()
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        outbox.Script.First = (_, _, _) => throw new InvalidOperationException(string.Concat(Enumerable.Repeat("😀", 3000)));
        outbox.Script.Second = (_, _, _) => throw new InvalidOperationException("second is broken");
        var id = await outbox.EnqueueAsync();

        await outbox.ProcessAsync();

        var row = await outbox.LoadAsync(id);
        row.Attempts.ShouldBe(1);
        row.LastError!.Length.ShouldBeLessThanOrEqualTo(2000);
        row.LastError.ShouldStartWith("FirstProbeHandler: ");
        row.LastError.ShouldEndWith("SecondProbeHandler: System.InvalidOperationException: second is broken");
    }

    /// <summary>A3a: the stored error is cut inside a surrogate pair for one of the two lengths.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("x")]
    public async Task ALongError_IsNeverCutInsideASurrogatePair(string prefix)
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        outbox.Script.First = (_, _, _) => throw new InvalidOperationException(prefix + string.Concat(Enumerable.Repeat("😀", 3000)));
        var id = await outbox.EnqueueAsync();

        (await outbox.ProcessAsync()).ShouldBe(1);

        var row = await outbox.LoadAsync(id);
        row.Attempts.ShouldBe(1);
        row.LastError!.Length.ShouldBeInRange(1998, 1999);
        row.LastError.ShouldEndWith("😀");
        row.LastError.ShouldNotContain('\uFFFD');
    }

    /// <summary>A3a AC 9: PostgreSQL text cannot hold these characters, and a failure that cannot be saved would block the queue.
    /// The texts are escaped, because an attribute cannot hold half a surrogate pair.</summary>
    [Theory]
    [InlineData(@"a\0b", @"a\uFFFDb")]
    [InlineData(@"a\uD83Db", @"a\uFFFDb")]
    [InlineData(@"a\uDE00b", @"a\uFFFDb")]
    [InlineData(@"\uDE00\uD83D", @"\uFFFD\uFFFD")]
    [InlineData(@"😀\0\uD83D", @"😀\uFFFD\uFFFD")]
    public async Task AnErrorPostgresCannotStore_IsSavedAsAFailedAttempt_AndTheNextMessageIsHandled(string escaped, string stored)
    {
        var message = Regex.Unescape(escaped);
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        var broken = await outbox.EnqueueAsync();
        var next = await outbox.EnqueueAsync();
        outbox.Script.First = (_, e, _) => e.Marker == broken ? throw new InvalidOperationException(message) : Task.CompletedTask;

        (await outbox.ProcessAsync()).ShouldBe(2);

        var row = await outbox.LoadAsync(broken);
        (row.ProcessedAt, row.Attempts).ShouldBe((null, 1));
        row.NextAttemptAt.ShouldNotBeNull();
        row.LastError.ShouldBe("FirstProbeHandler: System.InvalidOperationException: " + Regex.Unescape(stored));
        (await outbox.LoadAsync(next)).ProcessedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Delay_StartsWhenTheHandlersEnd()
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        outbox.Script.First = (_, _, _) => throw new InvalidOperationException("first is broken");
        outbox.Script.Second = (_, _, _) =>
        {
            outbox.Clock.Advance(TimeSpan.FromSeconds(3));
            return Task.CompletedTask;
        };
        var id = await outbox.EnqueueAsync();
        var claimedAt = outbox.Clock.GetUtcNow();

        await outbox.ProcessAsync();

        (await outbox.LoadAsync(id)).NextAttemptAt.ShouldBe(claimedAt.AddSeconds(3 + 10));
    }

    // AC 2
    [Fact]
    public async Task SlowHandler_DoesNotStopASecondProcessorFromTheNextMessage()
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        var slow = await outbox.EnqueueAsync();
        var next = await outbox.EnqueueAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        outbox.Script.First = async (_, e, _) =>
        {
            if (e.Marker == slow)
            {
                started.SetResult();
                await release.Task;
            }
        };

        var firstProcessor = outbox.ProcessAsync();
        try
        {
            await started.Task.WaitAsync(Timeout, Ct);

            (await outbox.ProcessAsync().WaitAsync(Timeout, Ct)).ShouldBe(1);

            (await outbox.LoadAsync(next)).ProcessedAt.ShouldNotBeNull();
            (await outbox.LoadAsync(slow)).ProcessedAt.ShouldBeNull();
        }
        finally
        {
            release.TrySetResult();
        }

        (await firstProcessor.WaitAsync(Timeout, Ct)).ShouldBe(1);
        (await outbox.LoadAsync(slow)).ProcessedAt.ShouldNotBeNull();
        outbox.Script.CallsOf("First", slow).ShouldBe(1);
        outbox.Script.CallsOf("First", next).ShouldBe(1);
    }

    [Fact]
    public async Task Batch_StopsAtBatchSize_AndCommitsEachMessageOnItsOwn()
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory, batchSize: 2);
        var first = await outbox.EnqueueAsync();
        var second = await outbox.EnqueueAsync();
        var third = await outbox.EnqueueAsync();
        var firstDoneWhileSecondRuns = false;
        outbox.Script.First = async (_, e, _) =>
        {
            if (e.Marker == second)
            {
                firstDoneWhileSecondRuns = (await outbox.LoadAsync(first)).ProcessedAt is not null;
            }
        };

        (await outbox.ProcessAsync()).ShouldBe(2);
        firstDoneWhileSecondRuns.ShouldBeTrue();
        (await outbox.LoadAsync(third)).ProcessedAt.ShouldBeNull();
        (await outbox.ProcessAsync()).ShouldBe(1);
        (await outbox.LoadAsync(third)).ProcessedAt.ShouldNotBeNull();
    }

    // AC 3
    [Theory]
    [InlineData("OrderCancelled")]
    [InlineData("OrderReturned")]
    public async Task CrashAfterTheHandlersCommitted_RepeatsThemWithoutADuplicateEffect(string eventName)
    {
        await factory.ExecuteAsync("DELETE FROM platform.outbox_messages WHERE processed_at IS NULL");
        var admin = await factory.SuperAdminClientAsync();
        var variantId = await admin.NewVariantAsync(stock: 20);
        var code = await admin.LivePromoCodeAsync(PricingTestHelpers.PromoCodeBody(value: 500, usageLimitPerCustomer: 5));
        var buyer = await factory.NewBuyerAsync();
        _ = await buyer.CheckoutIdAsync(variantId, 2, code);
        var orderId = await buyer.CheckoutIdAsync(variantId, 3, code);
        if (eventName == "OrderCancelled")
        {
            (await buyer.Client.CustomerCancelAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }
        else
        {
            await admin.AdvanceAsync(orderId, "Confirmed", "Preparing", "OutForDelivery", "Delivered");
            (await admin.AdminReturnAsync(orderId)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await StateAsync()).ShouldBe((15, 0, "Applied", 2));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var builder = new DbContextOptionsBuilder<ZebdaDbContext>();
            ZebdaDbContext.ConfigureNpgsql(builder, factory.ConnectionString);
            builder.AddInterceptors(new CrashBeforeMarkingProcessed(eventName));
            await using var db = new ZebdaDbContext(builder.Options);
            var processor = new OutboxProcessor(
                db,
                factory.Services.GetRequiredService<IServiceScopeFactory>(),
                factory.Services.GetRequiredService<DomainEventTypeRegistry>(),
                factory.Services.GetRequiredService<IOptions<OutboxOptions>>(),
                factory.Clock,
                NullLogger<OutboxProcessor>.Instance);
            await Should.ThrowAsync<SimulatedCrashException>(() => processor.ProcessBatchAsync(Ct));
        }

        // The handlers' work is committed, the message is not marked.
        (await StateAsync()).ShouldBe((18, 1, "Reversed", 1));
        (await MessageAsync()).ShouldBe((false, 0));

        await factory.DrainOutboxAsync();

        (await MessageAsync()).ShouldBe((true, 0));
        (await StateAsync()).ShouldBe((18, 1, "Reversed", 1));

        async Task<(int Stock, int Restores, string Redemption, int TimesRedeemed)> StateAsync() => (await factory.QueryAsync(
            $"""
            SELECT v.stock_qty,
                   (SELECT count(*)::int FROM catalog.stock_movements WHERE reference_id = '{orderId}' AND reason = '{eventName}'),
                   r.status, c.times_redeemed
            FROM catalog.product_variants v, pricing.promo_code_redemptions r JOIN pricing.promo_codes c ON c.id = r.promo_code_id
            WHERE v.id = '{variantId}' AND r.order_id = '{orderId}'
            """,
            r => (r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetInt32(3)))).Single();

        async Task<(bool Processed, int Attempts)> MessageAsync() => (await factory.QueryAsync(
            $"SELECT processed_at IS NOT NULL, attempts FROM platform.outbox_messages WHERE type LIKE '%.{eventName}' AND payload->>'orderId' = '{orderId}'",
            r => (r.GetBoolean(0), r.GetInt32(1)))).Single();
    }

    // AC 4
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EachHandler_HasItsOwnDbContext_AndAnOpenTransactionStaysWithItsOwner(bool firstThrows)
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        ZebdaDbContext? firstContext = null;
        ZebdaDbContext? secondContext = null;
        var secondSawTransaction = true;
        var secondSawTrackedRows = true;
        outbox.Script.First = async (db, e, ct) =>
        {
            firstContext = db;
            await db.Database.BeginTransactionAsync(ct);
            OutboxHarness.AddEffect(db, "first", e.Marker);
            await db.SaveChangesAsync(ct);
            OutboxHarness.AddEffect(db, "first", e.Marker);
            if (firstThrows)
            {
                throw new InvalidOperationException("left a transaction open");
            }
        };
        outbox.Script.Second = async (db, e, ct) =>
        {
            secondContext = db;
            secondSawTransaction = db.Database.CurrentTransaction is not null;
            secondSawTrackedRows = db.ChangeTracker.Entries().Any();
            await CommitEffect("second")(db, e, ct);
        };
        var id = await outbox.EnqueueAsync();

        await outbox.ProcessAsync();

        firstContext.ShouldNotBeNull();
        secondContext.ShouldNotBeNull();
        secondContext.ShouldNotBeSameAs(firstContext);
        secondSawTransaction.ShouldBeFalse();
        secondSawTrackedRows.ShouldBeFalse();
        (await outbox.CountEffectsAsync("first", id)).ShouldBe(0);
        (await outbox.CountEffectsAsync("second", id)).ShouldBe(1);
        (await outbox.LoadAsync(id)).Attempts.ShouldBe(firstThrows ? 1 : 0);
    }

    [Fact]
    public async Task LastAttempt_LogsOneError_AndTheRowStaysForReview()
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        outbox.Script.First = (_, _, _) => throw new InvalidOperationException("always broken");
        var id = await outbox.EnqueueAsync();

        foreach (var delay in new int?[] { 10, 20, 40, 80, 160, 320, 640, 900, 900, null })
        {
            outbox.Logs.At(LogLevel.Error).ShouldBeEmpty();
            (await outbox.ProcessAsync()).ShouldBe(1);
            (await outbox.LoadAsync(id)).NextAttemptAt.ShouldBe(delay is null ? null : outbox.Clock.GetUtcNow().AddSeconds(delay.Value));
            outbox.Clock.Advance(TimeSpan.FromSeconds(delay ?? 0));
        }

        outbox.Clock.Advance(TimeSpan.FromDays(1));
        (await outbox.ProcessAsync()).ShouldBe(0);

        var error = outbox.Logs.At(LogLevel.Error).ShouldHaveSingleItem();
        error.ShouldContain(id.ToString());
        error.ShouldContain(typeof(ProbeEvent).FullName!);
        outbox.Logs.At(LogLevel.Warning).Count().ShouldBe(10);
        var row = await outbox.LoadAsync(id);
        row.ProcessedAt.ShouldBeNull();
        row.Attempts.ShouldBe(10);
        row.NextAttemptAt.ShouldBeNull();
        row.LastError!.ShouldContain("always broken");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Shutdown_InsideAHandler_IsNotAFailedAttempt(bool throwsCancellation)
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        using var shutdown = new CancellationTokenSource();
        outbox.Script.First = (_, _, _) => throw new InvalidOperationException("failed before the shutdown");
        outbox.Script.Second = async (_, _, ct) =>
        {
            await shutdown.CancelAsync();
            throw throwsCancellation ? new OperationCanceledException(ct) : new IOException("connection closed by the shutdown");
        };
        var id = await outbox.EnqueueAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => outbox.ProcessAsync(shutdown.Token));

        var row = await outbox.LoadAsync(id);
        (row.ProcessedAt, row.Attempts, row.LastError, row.NextAttemptAt).ShouldBe((null, 0, null, null));

        outbox.Script.First = outbox.Script.Second = (_, _, _) => Task.CompletedTask;
        (await outbox.ProcessAsync()).ShouldBe(1);
        (await outbox.LoadAsync(id)).ProcessedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task Shutdown_AfterTheLastHandlerFinished_StillMarksTheMessage()
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        using var shutdown = new CancellationTokenSource();
        outbox.Script.Second = (_, _, _) => shutdown.CancelAsync();
        var id = await outbox.EnqueueAsync();
        var next = await outbox.EnqueueAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => outbox.ProcessAsync(shutdown.Token));

        (await outbox.LoadAsync(id)).ProcessedAt.ShouldNotBeNull();
        (await outbox.LoadAsync(next)).ProcessedAt.ShouldBeNull();
    }

    [Fact]
    public async Task TimeoutInsideAHandler_IsAFailedAttempt_AndTheBackgroundServiceKeepsRunning()
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        var timedOut = await outbox.EnqueueAsync();
        var next = await outbox.EnqueueAsync();
        var nextHandled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        outbox.Script.First = (_, e, _) => e.Marker == timedOut ? throw new TaskCanceledException("HTTP timeout") : Task.CompletedTask;
        outbox.Script.Second = (_, e, _) =>
        {
            if (e.Marker == next)
            {
                nextHandled.TrySetResult();
            }

            return Task.CompletedTask;
        };

        using var service = outbox.CreateBackgroundService();
        await service.StartAsync(Ct);
        await nextHandled.Task.WaitAsync(Timeout, Ct);
        await service.StopAsync(Ct);

        service.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
        var row = await outbox.LoadAsync(timedOut);
        row.Attempts.ShouldBe(1);
        row.LastError!.ShouldContain("HTTP timeout");
        (await outbox.LoadAsync(next)).ProcessedAt.ShouldNotBeNull();
    }

    /// <summary>A3a: also a cancellation that is not a shutdown, which would otherwise stop the API host.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFailingPoll_IsLogged_AndTheNextPollHandlesTheMessage(bool cancellation)
    {
        await using var outbox = await OutboxHarness.CreateAsync(factory);
        var id = await outbox.EnqueueAsync();
        var handled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        outbox.Script.Second = (_, _, _) =>
        {
            handled.TrySetResult();
            return Task.CompletedTask;
        };
        outbox.PollFaults.Enqueue(cancellation ? new TaskCanceledException("connect timeout") : new IOException("database is down"));

        using var service = outbox.CreateBackgroundService();
        await service.StartAsync(Ct);
        await handled.Task.WaitAsync(Timeout, Ct);
        await service.StopAsync(Ct);

        service.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
        outbox.Logs.At(LogLevel.Error).ShouldBe(["Outbox polling failed"]);
        var row = await outbox.LoadAsync(id);
        row.ProcessedAt.ShouldNotBeNull();
        row.Attempts.ShouldBe(0);
    }

    [Fact]
    public async Task Migration_KeepsExistingRowsProcessable_AndReverts()
    {
        var connectionString = await factory.CreateDatabaseAsync("zebda_outbox_upgrade");
        await using var db = ZebdaApiFactory.CreateDbContext(connectionString);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(BeforeThisMigration, Ct);
        var (fresh, failedBefore, exhausted, processed) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        foreach (var (id, attempts, isProcessed) in new[] { (fresh, 0, false), (failedBefore, 9, false), (exhausted, 10, false), (processed, 0, true) })
        {
            await db.Database.ExecuteSqlAsync(
                $"""
                INSERT INTO platform.outbox_messages (id, type, payload, occurred_at, attempts, processed_at)
                VALUES ({id}, {typeof(ProbeEvent).FullName}, jsonb_build_object('marker', {id}), now(), {attempts}, CASE WHEN {isProcessed} THEN now() END)
                """,
                Ct);
        }

        await migrator.MigrateAsync(cancellationToken: Ct);

        db.Database.HasPendingModelChanges().ShouldBeFalse();
        await using (var outbox = new OutboxHarness(connectionString))
        {
            (await outbox.ProcessAsync()).ShouldBe(2);
            outbox.Script.Calls.Where(c => c.Handler == "First").Select(c => c.Marker).ShouldBe([fresh, failedBefore], ignoreOrder: true);
            (await outbox.LoadAsync(exhausted)).ProcessedAt.ShouldBeNull();
        }

        await migrator.MigrateAsync(BeforeThisMigration, Ct);
        await migrator.MigrateAsync(cancellationToken: Ct);
        (await db.OutboxMessages.CountAsync(Ct)).ShouldBe(4);
    }

    [Fact]
    public async Task ClaimQuery_UsesTheUnprocessedIndex()
    {
        var connectionString = await factory.CreateDatabaseAsync("zebda_outbox_plan");
        await using var db = ZebdaApiFactory.CreateDbContext(connectionString);
        await db.Database.MigrateAsync(Ct);

        // 20,000 processed rows and 200 open ones: exhausted, waiting and due.
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO platform.outbox_messages (id, type, payload, occurred_at, attempts, processed_at, next_attempt_at)
            SELECT gen_random_uuid(), 'x', '{{}}', now() - n * interval '1 second',
                   CASE WHEN n % 100 = 1 THEN 10 ELSE 0 END,
                   CASE WHEN n > 200 THEN now() END,
                   CASE WHEN n <= 200 AND n % 3 = 0 THEN now() + interval '10 minutes' END
            FROM generate_series(1, 20200) n;
            """,
            Ct);
        await db.Database.ExecuteSqlRawAsync("ANALYZE platform.outbox_messages", Ct);

        var plan = await db.Database.SqlQueryRaw<string>("EXPLAIN " + OutboxProcessor.ClaimSql, 10, DateTimeOffset.UtcNow).ToListAsync(Ct);

        var text = string.Join('\n', plan);
        text.ShouldContain("Index Scan using ix_outbox_messages_unprocessed");
        text.ShouldNotContain("Sort");
    }

    private static Func<ZebdaDbContext, ProbeEvent, CancellationToken, Task> CommitEffect(string name) => (db, e, ct) =>
    {
        OutboxHarness.AddEffect(db, name, e.Marker);
        return db.SaveChangesAsync(ct);
    };

    private sealed class SimulatedCrashException : Exception;

    /// <summary>Throws when the processor is about to store the outcome of the given event: its handlers have committed by then.</summary>
    private sealed class CrashBeforeMarkingProcessed(string eventName) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            eventData.Context!.ChangeTracker.Entries<OutboxMessage>().Any(e => e.Entity.Type.EndsWith("." + eventName, StringComparison.Ordinal))
                ? throw new SimulatedCrashException()
                : ValueTask.FromResult(result);
    }
}
