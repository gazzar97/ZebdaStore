using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog.Events;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Infrastructure.Rewards.Jobs;

namespace Zebda.Api.IntegrationTests.Rewards;

/// <summary>P5 A4a AC 9 and 10. The database is shared, so only this test's customers are asserted.</summary>
[Collection(ApiCollection.Name)]
public sealed class RewardJobsTests(ZebdaApiFactory factory) : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2027, 2, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly Guid _customer = Guid.CreateVersion7();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        factory.Clock.Freeze(Start);

        // Rows of the schema tests, which have no balance row.
        await factory.ExecuteAsync("DELETE FROM rewards.reward_ledger l WHERE NOT EXISTS (SELECT 1 FROM rewards.reward_balances b WHERE b.customer_id = l.customer_id) AND l.entry_type = 'SpendReversed'");
        await factory.ExecuteAsync("DELETE FROM rewards.reward_ledger l WHERE NOT EXISTS (SELECT 1 FROM rewards.reward_balances b WHERE b.customer_id = l.customer_id)");
    }

    public ValueTask DisposeAsync()
    {
        factory.Clock.Reset();
        return ValueTask.CompletedTask;
    }

    // AC 9
    [Fact]
    public async Task Expiry_RecordsEachDueLotOnce_AndLeavesTheOthers()
    {
        var a = await factory.GiveCreditAsync(_customer, 500, days: 5);
        var b = await factory.GiveCreditAsync(_customer, 300, days: 7);
        var c = await factory.GiveCreditAsync(_customer, 200, days: 8);
        await SpendAsync(100);
        var (dueNow, dueLater) = (Guid.CreateVersion7(), Guid.CreateVersion7()); // Selected, or not, for one lot only.
        await factory.GiveCreditAsync(dueNow, 40, days: 7);
        await factory.GiveCreditAsync(dueLater, 40, days: 8);
        factory.Clock.Advance(TimeSpan.FromDays(7)); // B expires exactly now.

        (await ExpireAsync()).ShouldBeGreaterThanOrEqualTo(3);

        (await factory.CreditRowsAsync(dueNow)).ShouldBe([("Earned", 40), ("Expired", -40)]);
        (await factory.CreditRowsAsync(dueLater)).ShouldBe([("Earned", 40)]);

        var once = await factory.CreditSnapshotAsync(_customer);
        (await factory.QueryAsync(
                $"""
                SELECT o.source_id, e.amount, e.state, e.source_type, e.created_at FROM rewards.reward_ledger e JOIN rewards.reward_ledger o ON o.id = e.source_id
                WHERE e.customer_id = '{_customer}' AND e.entry_type = 'Expired'
                """,
                r => (r.GetGuid(0), r.GetInt64(1), r.GetString(2), r.GetString(3), r.GetFieldValue<DateTimeOffset>(4))))
            .ShouldBe([(a, -400, "Available", "LedgerEntry", Start.AddDays(7)), (b, -300, "Available", "LedgerEntry", Start.AddDays(7))], ignoreOrder: true);
        (await factory.LotsAsync(_customer)).ShouldBe([(a, 0), (b, 0), (c, 200)]);
        (await factory.BalanceAsync(_customer)).ShouldBe(200);
        await factory.ShouldHoldLedgerInvariantsAsync(_customer);

        (await ExpireAsync()).ShouldBe(0);
        (await factory.CreditSnapshotAsync(_customer)).ShouldBe(once);
    }

    [Fact]
    public async Task TwoRunsInParallel_RecordEachLotOnce()
    {
        var customers = Enumerable.Range(0, 30).Select(_ => Guid.CreateVersion7()).ToList();
        foreach (var customer in customers)
        {
            await factory.GiveCreditAsync(customer, 500, days: 1);
            await factory.GiveCreditAsync(customer, 300, days: 2);
        }

        await ExpireAsync(); // Lots of other tests.
        factory.Clock.Advance(TimeSpan.FromDays(3));

        var counts = await Task.WhenAll(ExpireAsync(), ExpireAsync());

        foreach (var customer in customers)
        {
            (await factory.CreditRowsAsync(customer)).Where(r => r.Type == "Expired").Select(r => r.Amount).ShouldBe([-500, -300], ignoreOrder: true);
            (await factory.BalanceAsync(customer)).ShouldBe(0);
        }

        counts.Sum().ShouldBeGreaterThanOrEqualTo(60);
    }

    /// <summary>More than two pages, and the first customer always fails: they are skipped, logged and make the run fail at the end.</summary>
    [Fact]
    public async Task ACustomerThatFails_DoesNotStopTheOthers_AndTheRunFails()
    {
        var broken = new Guid("00000000-0000-0000-0000-000000000001");
        await factory.ExecuteAsync(
            $"""
            CREATE TEMP TABLE c AS SELECT '{broken}'::uuid AS id UNION ALL SELECT gen_random_uuid() FROM generate_series(1, 210);
            INSERT INTO rewards.reward_balances SELECT id, 10, 0, now() FROM c WHERE id <> '{broken}';
            INSERT INTO rewards.reward_ledger (id, customer_id, entry_type, amount, state, available_at, expires_at, remaining_amount, source_type, source_id, created_at)
            SELECT gen_random_uuid(), id, 'Earned', 10, 'Available', now(), '{Start.AddDays(-1):O}', 10, 'CampaignReward', gen_random_uuid(), '{Start:O}' FROM c;
            """);
        try
        {
            var ex = await Should.ThrowAsync<InvalidOperationException>(ExpireAsync);

            ex.Message.ShouldContain("1 customer(s)");
            (await factory.QueryAsync("SELECT customer_id FROM rewards.reward_ledger WHERE remaining_amount > 0 AND expires_at <= '" + Start.ToString("O") + "'", r => r.GetGuid(0))).ShouldBe([broken]);
            factory.Logs.Events.Count(e => e.Level == LogEventLevel.Error && Property(e, "CustomerId") == broken.ToString() && e.Exception is not null).ShouldBe(1);
        }
        finally
        {
            await factory.ExecuteAsync($"DELETE FROM rewards.reward_ledger WHERE customer_id = '{broken}'");
        }
    }

    /// <summary>
    /// A 1000 that is due, B 500 that is not, and an order that spent 300 of A. Whatever runs next to the job, the result is that of one
    /// of the two orders, which is the same here for all but the checkout's credit.
    /// </summary>
    [Theory]
    [InlineData("restore", 800)]
    [InlineData("reversal", 200)]
    [InlineData("addition", 600)]
    [InlineData("deduction", 100)]
    [InlineData("spend", 100)]
    public async Task NextToAnotherOperation_TheResultIsOneOfTheTwoOrders(string operation, long expected)
    {
        for (var round = 0; round < 10; round++)
        {
            factory.Clock.Freeze(Start);
            var customer = operation is "addition" or "deduction" ? (await factory.SignInCustomerAsync()).CustomerId : Guid.CreateVersion7();
            var a = await factory.GiveCreditAsync(customer, 1_000, days: 1);
            var order = Guid.CreateVersion7();
            await factory.InLedgerAsync(async l => (await l.TrySpendAsync(customer, order, 300, Ct)).ShouldBeTrue());
            var b = await factory.GiveCreditAsync(customer, 500, days: 30);
            factory.Clock.Advance(TimeSpan.FromDays(2));
            var admin = operation is "addition" or "deduction" ? await factory.SuperAdminClientAsync() : null;

            await Task.WhenAll(ExpireAsync(), operation switch
            {
                "restore" => factory.InLedgerAsync(l => l.RestoreSpendAsync(customer, order, Ct)),
                "reversal" => factory.ReverseCreditAsync(a),
                "addition" => admin!.AdjustAsync(customer, 100),
                "deduction" => admin!.AdjustAsync(customer, -400),
                _ => factory.InLedgerAsync(async l => (await l.TrySpendAsync(customer, Guid.CreateVersion7(), 400, Ct)).ShouldBeTrue()),
            });

            (await factory.CreditRowsAsync(customer)).Where(r => r.Type == "Expired").Select(r => r.Amount).ShouldBe([-700]);
            (await factory.BalanceAsync(customer)).ShouldBe(expected);
            (await factory.LotsAsync(customer)).Single(l => l.Source == b).Remaining.ShouldBe(operation is "restore" or "addition" ? 500 : expected);
            await factory.ShouldHoldLedgerInvariantsAsync(customer);
        }
    }

    // AC 10
    [Theory]
    [InlineData("UPDATE rewards.reward_balances SET available = available + 7 WHERE customer_id = '{0}'", "available:700:707", "lots:707:700")]
    [InlineData("UPDATE rewards.reward_balances SET pending = 9 WHERE customer_id = '{0}'", "pending:0:9")]
    [InlineData("UPDATE rewards.reward_ledger SET remaining_amount = 650 WHERE customer_id = '{0}' AND remaining_amount = 700", "lots:700:650")]
    [InlineData("UPDATE rewards.reward_ledger SET remaining_amount = 701 WHERE customer_id = '{0}' AND remaining_amount = 700", "lot:700:701", "lots:700:701")]
    [InlineData("DELETE FROM rewards.reward_balances WHERE customer_id = '{0}'", "balance-row:1:0")]
    [InlineData("UPDATE rewards.reward_ledger SET amount = -1300 WHERE customer_id = '{0}' AND entry_type = 'Spent'", "allocations:1300:300", "available:-300:700")]
    [InlineData("UPDATE rewards.reward_balances SET available = -301 WHERE customer_id = '{0}'", "available:700:-301", "debt:300:301", "lots:0:700")]
    [InlineData(
        "INSERT INTO rewards.reward_ledger (id, customer_id, entry_type, amount, state, available_at, expires_at, remaining_amount, source_type, source_id, origin_entry_id, created_at) "
        + "SELECT gen_random_uuid(), customer_id, 'SpendReversed', 200, 'Available', now(), now(), 0, 'Order', source_id, "
        + "(SELECT id FROM rewards.reward_ledger WHERE customer_id = '{0}' AND entry_type = 'Earned'), now() FROM rewards.reward_ledger WHERE customer_id = '{0}' AND entry_type = 'Spent'",
        "available:900:700", "restored:300:200")]
    [InlineData(
        "INSERT INTO rewards.reward_ledger (id, customer_id, entry_type, amount, state, available_at, source_type, source_id, reason, created_by_admin_id, created_at) "
        + "VALUES (gen_random_uuid(), '{0}', 'Adjustment', -100, 'Available', now(), 'Admin', gen_random_uuid(), 'x', gen_random_uuid(), now())",
        "allocations:100:0", "available:600:700")]
    public async Task Reconcile_ReportsEachDifference_AndChangesNothing(string corruption, params string[] findings)
    {
        await factory.GiveCreditAsync(_customer, 1_000);
        await SpendAsync(300);

        await ShouldReportAsync(corruption, findings);
    }

    /// <summary>300 came back from a cancelled order, so only the 200 of the second one can be a debt.</summary>
    [Fact]
    public async Task Reconcile_Debt_DoesNotCountCreditThatAnOrderGaveBack()
    {
        await factory.GiveCreditAsync(_customer, 1_000);
        var cancelled = Guid.CreateVersion7();
        await factory.InLedgerAsync(async l => (await l.TrySpendAsync(_customer, cancelled, 300, Ct)).ShouldBeTrue());
        await factory.InLedgerAsync(l => l.RestoreSpendAsync(_customer, cancelled, Ct));
        await SpendAsync(200);

        await ShouldReportAsync("UPDATE rewards.reward_balances SET available = -250 WHERE customer_id = '{0}'", "available:800:-250", "debt:200:250", "lots:0:800");
    }

    [Fact]
    public async Task Reconcile_Lot_AnExpiredLotHasNothingLeft()
    {
        await factory.GiveCreditAsync(_customer, 1_000, days: 1);
        factory.Clock.Advance(TimeSpan.FromDays(1));
        await ExpireAsync();

        await ShouldReportAsync("UPDATE rewards.reward_ledger SET remaining_amount = 100 WHERE customer_id = '{0}' AND entry_type = 'Earned'", "lot:0:100", "lots:0:100");
    }

    /// <summary>The ledger is valid before the corruption; its rows are removed afterwards.</summary>
    private async Task ShouldReportAsync(string corruption, params string[] findings)
    {
        (await FindingsAsync(_customer)).ShouldBeEmpty();
        await factory.ExecuteAsync(string.Format(System.Globalization.CultureInfo.InvariantCulture, corruption, _customer));
        var before = await factory.CreditSnapshotAsync(_customer);
        try
        {
            (await FindingsAsync(_customer)).ShouldBe(findings);

            (await factory.CreditSnapshotAsync(_customer)).ShouldBe(before);
        }
        finally
        {
            await factory.ExecuteAsync(
                $"""
                DELETE FROM rewards.reward_spend_allocations WHERE spend_entry_id IN (SELECT id FROM rewards.reward_ledger WHERE customer_id = '{_customer}');
                DELETE FROM rewards.reward_ledger WHERE customer_id = '{_customer}' AND origin_entry_id IS NOT NULL;
                DELETE FROM rewards.reward_ledger WHERE customer_id = '{_customer}';
                DELETE FROM rewards.reward_balances WHERE customer_id = '{_customer}';
                """);
        }
    }

    /// <summary>Examples 4, 7 and 10, and credit that is due but not recorded. Example 4 with the job: debt 1000, add 600, 100 days pass.</summary>
    [Fact]
    public async Task Reconcile_FindsNothingInValidLedgers()
    {
        var customers = new List<Guid>();
        for (var i = 0; i < 4; i++)
        {
            customers.Add((await factory.SignInCustomerAsync()).CustomerId);
        }

        var (ex4, ex7, ex10, due) = (customers[0], customers[1], customers[2], customers[3]);
        var admin = await factory.SuperAdminClientAsync();
        var reward = await factory.GiveCreditAsync(ex4, 1_000);
        await factory.InLedgerAsync(l => l.TrySpendAsync(ex4, Guid.CreateVersion7(), 1_000, Ct));
        await factory.ReverseCreditAsync(reward);
        (await admin.AdjustAsync(ex4, 600)).EnsureSuccessStatusCode();
        reward = await factory.GiveCreditAsync(ex7, 1_000, days: 30);
        await factory.GiveCreditAsync(ex7, 500);
        (await admin.AdjustAsync(ex7, -1_000)).EnsureSuccessStatusCode();
        await factory.ReverseCreditAsync(reward);
        (await admin.AdjustAsync(ex10, 1_000)).EnsureSuccessStatusCode();
        factory.Clock.Advance(TimeSpan.FromDays(85));
        var order = Guid.CreateVersion7();
        await factory.InLedgerAsync(async l => (await l.TrySpendAsync(ex10, order, 1_000, Ct)).ShouldBeTrue());
        factory.Clock.Advance(TimeSpan.FromDays(15));
        await factory.InLedgerAsync(l => l.RestoreSpendAsync(ex10, order, Ct));
        await factory.InLedgerAsync(async l => (await l.TrySpendAsync(ex10, Guid.CreateVersion7(), 400, Ct)).ShouldBeTrue());
        await ExpireAsync();
        await factory.GiveCreditAsync(due, 50, days: 1);
        factory.Clock.Advance(TimeSpan.FromDays(1));

        (await factory.BalanceAsync(ex4)).ShouldBe(-400);
        (await factory.CreditRowsAsync(ex4)).ShouldNotContain(r => r.Type == "Expired");
        (await factory.LotsAsync(ex4)).Select(l => l.Remaining).ShouldBe([0, 0]);
        (await FindingsAsync([.. customers])).ShouldBeEmpty();
    }

    /// <summary>D-078: a row from before the limit was lowered stays valid, and is undone in steps.</summary>
    [Fact]
    public async Task AnAdjustmentAboveTodaysLimit_IsListed_PassesTheReconciliation_AndCanBeUndone()
    {
        var customer = (await factory.SignInCustomerAsync()).CustomerId;
        var admin = await factory.SuperAdminClientAsync();
        await factory.ExecuteAsync(
            $"""
            INSERT INTO rewards.reward_ledger (id, customer_id, entry_type, amount, state, available_at, expires_at, remaining_amount, source_type, source_id, reason, created_by_admin_id, created_at)
            VALUES (gen_random_uuid(), '{customer}', 'Adjustment', 250000, 'Available', '{Start.AddDays(-1):O}', '{Start.AddDays(89):O}', 250000, 'Admin', gen_random_uuid(), 'تعويض قديم', gen_random_uuid(), '{Start.AddDays(-1):O}');
            INSERT INTO rewards.reward_balances (customer_id, available, pending, updated_at) VALUES ('{customer}', 250000, 0, '{Start.AddDays(-1):O}');
            """);

        var ledger = await admin.AdminLedgerAsync(customer);
        var item = ledger.GetProperty("entries").GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        (ledger.Long("available"), item.Long("amount"), item.Long("remaining"), item.GetProperty("reason").GetString()).ShouldBe((250_000, 250_000, 250_000, "تعويض قديم"));
        (await FindingsAsync(customer)).ShouldBeEmpty();

        var balances = new List<long>();
        foreach (var amount in new[] { -100_000, -100_000, -50_000 })
        {
            (await admin.AdjustAsync(customer, amount)).EnsureSuccessStatusCode(); // each with a key of its own
            balances.Add(await factory.BalanceAsync(customer));
        }

        balances.ShouldBe([150_000, 50_000, 0]);
        (await factory.CreditRowsAsync(customer)).ShouldBe([("Adjustment", 250_000), ("Adjustment", -100_000), ("Adjustment", -100_000), ("Adjustment", -50_000)], ignoreOrder: true);
        (await FindingsAsync(customer)).ShouldBeEmpty();
        await factory.ShouldHoldLedgerInvariantsAsync(customer);
    }

    /// <summary>In a database of its own, for the totals: one line when clean, otherwise at most 50 findings and the whole total.</summary>
    [Fact]
    public async Task Reconcile_LogsAtMostFiftyFindings_AndTheTotal()
    {
        await using var db = ZebdaApiFactory.CreateDbContext(await factory.CreateDatabaseAsync("zebda_rewards_reconcile"));
        await db.Database.MigrateAsync(Ct);
        using var logs = new LogCapture();
        using var loggers = LoggerFactory.Create(b => b.AddProvider(logs));
        var job = new ReconcileRewardBalancesJob(db, loggers.CreateLogger<ReconcileRewardBalancesJob>());

        (await job.RunAsync(Ct)).ShouldBe(0);

        logs.At(LogLevel.Error).ShouldBeEmpty();
        logs.At(LogLevel.Information).Count(m => m.Contains("no differences", StringComparison.Ordinal)).ShouldBe(1);

        // Each has a wrong balance and, for the positive ones, also no lots.
        await db.Database.ExecuteSqlRawAsync("INSERT INTO rewards.reward_balances SELECT gen_random_uuid(), 5, 0, now() FROM generate_series(1, 40)", Ct);

        (await job.RunAsync(Ct)).ShouldBe(80);

        logs.At(LogLevel.Error).Count(m => m.StartsWith("Reward ledger check", StringComparison.Ordinal)).ShouldBe(50);
        logs.At(LogLevel.Error).Last().ShouldBe("Reward ledger reconciliation found 80 differences; nothing was changed");
        logs.At(LogLevel.Information).Count(m => m.Contains("no differences", StringComparison.Ordinal)).ShouldBe(1);
    }

    private Task SpendAsync(long amount) =>
        factory.InLedgerAsync(async l => (await l.TrySpendAsync(_customer, Guid.CreateVersion7(), amount, Ct)).ShouldBeTrue());

    private async Task<int> ExpireAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ExpireRewardCreditJob>().RunAsync(Ct);
    }

    /// <summary>Runs the job; the findings it logged for these customers as <c>check:expected:actual</c>, sorted.</summary>
    private async Task<List<string>> FindingsAsync(params Guid[] customers)
    {
        var earlier = factory.Logs.Events.Count;
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReconcileRewardBalancesJob>().RunAsync(Ct);
        return
        [
            .. factory.Logs.Events.Skip(earlier)
                .Where(e => e.Level == LogEventLevel.Error && customers.Any(c => Property(e, "CustomerId") == c.ToString()))
                .Select(e => $"{Property(e, "Check")}:{Property(e, "Expected")}:{Property(e, "Actual")}").Order(StringComparer.Ordinal),
        ];
    }

    private static string? Property(LogEvent log, string name) => log.Properties.TryGetValue(name, out var value) ? value.ToString().Trim('"') : null;
}
