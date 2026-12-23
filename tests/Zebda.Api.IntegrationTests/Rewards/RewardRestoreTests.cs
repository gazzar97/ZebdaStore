using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Application.Rewards.Contracts;

namespace Zebda.Api.IntegrationTests.Rewards;

/// <summary>
/// P5 A3a: restoring an order's credit on PostgreSQL. Each step is its own transaction and DbContext unless a test says
/// otherwise, so the rules see only what the repository loads.
/// </summary>
[Collection(ApiCollection.Name)]
public class RewardRestoreTests(ZebdaApiFactory factory)
{
    private static readonly DateTimeOffset Start = new(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);

    private readonly Guid _customer = Guid.CreateVersion7();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task E4_LapsedCredit_ComesBackForSevenDays_AndTheUnspentPartIsExpired()
    {
        using var clock = factory.Clock.Freeze(Start);
        var a = await EarnAsync(1000, days: 5);
        var order = await SpendAsync(600);
        factory.Clock.Advance(TimeSpan.FromDays(15));

        await RestoreAsync(order);

        (await AmountsAsync("Expired")).ShouldBe([-400]);
        (await RestoredAsync(order)).ShouldBe([(a, 600, 600, 7)]);
        (await BalanceAsync()).ShouldBe(600);
        await ShouldHoldInvariantsAsync();
    }

    [Fact]
    public async Task E5_TwoLots_GiveOneRowEach_AndTheOldRowsStay()
    {
        using var clock = factory.Clock.Freeze(Start);
        var a = await EarnAsync(500, days: 3);
        var b = await EarnAsync(1000, days: 20);
        var order = await SpendAsync(1200);
        var before = await SnapshotAsync();

        await RestoreAsync(order);

        (await RestoredAsync(order)).ShouldBe([(a, 500, 500, 7), (b, 700, 700, 20)]);
        (await BalanceAsync()).ShouldBe(1500);
        var after = await SnapshotAsync();
        after.Intersect(before).Count().ShouldBe(before.Count - 1); // Only the balance row changed.
        after.Count.ShouldBe(before.Count + 2);
        await ShouldHoldInvariantsAsync();
        (await TrySpendAsync(Guid.CreateVersion7(), 1501)).ShouldBeFalse();
        (await TrySpendAsync(Guid.CreateVersion7(), 1500)).ShouldBeTrue();
        await ShouldHoldInvariantsAsync();
    }

    /// <summary>The restored lot and its <c>Expired</c> row must be read for the reversal, or B would lose 1000.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task E8_RestoredCreditThatLapsed_IsNotReversedAgain(bool lapsedEarlier)
    {
        using var clock = factory.Clock.Freeze(Start);
        var a = await EarnAsync(1000, days: 3);
        var order = await SpendAsync(1000);
        await EarnAsync(1000, days: 90);
        await RestoreAsync(order);
        factory.Clock.Advance(TimeSpan.FromDays(7));
        if (lapsedEarlier)
        {
            await ExpireDueLotsAsync();
        }

        await ReverseAsync(a);

        (await AmountsAsync("Expired")).ShouldBe([-1000]);
        (await AmountsAsync("Reversed")).ShouldBe([0]);
        (await BalanceAsync()).ShouldBe(1000);
        await ShouldHoldInvariantsAsync();
    }

    /// <summary>The account-wide credit in orders must be read, and only this customer's, or B's reversal would create debt.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task E9_AReversalNeverTakesMoreThanTheCustomerHoldsOrHasInOrders(bool lapsedEarlier)
    {
        using var clock = factory.Clock.Freeze(Start);
        await new RewardRestoreTests(factory).EarnAndSpendAsync(5000);
        var a = await EarnAsync(1000, days: 3);
        var b = await EarnAsync(1000, days: 90);
        var order = await SpendAsync(1000);
        await ReverseAsync(a);
        await RestoreAsync(order);
        (await BalanceAsync()).ShouldBe(1000);
        factory.Clock.Advance(TimeSpan.FromDays(8));
        if (lapsedEarlier)
        {
            await ExpireDueLotsAsync();
        }

        await ReverseAsync(b);

        (await BalanceAsync()).ShouldBe(0);
        (await AmountsAsync("Reversed")).ShouldBe([-1000, 0], ignoreOrder: true);
        await ShouldHoldInvariantsAsync();

        // The outbox may repeat B's reversal after new credit arrived: that credit stays.
        await EarnAsync(1000, days: 90);
        var before = await SnapshotAsync();
        await ReverseAsync(b);
        (await SnapshotAsync()).ShouldBe(before);
        (await BalanceAsync()).ShouldBe(1000);
    }

    /// <summary>The limit of rule 7 between 0 and the whole reward, without and with debt (A3a Team Lead suggestion 1).</summary>
    [Theory]
    [InlineData(false, -300)]
    [InlineData(true, -800)]
    public async Task AReversalLimitedToPartOfTheReward_TakesOnlyThatPart_AlsoOnTopOfDebt(bool withDebt, long expectedBalance)
    {
        using var clock = factory.Clock.Freeze(Start);
        var a = await EarnAsync(1000, days: 3);
        var b = await EarnAsync(1000, days: 90);
        var order = await SpendAsync(1000);
        await ReverseAsync(a);
        await RestoreAsync(order);
        await SpendAsync(300);
        factory.Clock.Advance(TimeSpan.FromDays(8));
        if (withDebt)
        {
            var d = await EarnAsync(500, days: 90);
            await SpendAsync(500);
            await ReverseAsync(d);
            (await BalanceAsync()).ShouldBe(-500);
        }

        await ReverseAsync(b);

        (await factory.QueryAsync(
                $"SELECT amount FROM rewards.reward_ledger WHERE customer_id = '{_customer}' AND entry_type = 'Reversed' AND source_id = '{b}'",
                r => r.GetInt64(0)))
            .ShouldBe([-300]);
        (await BalanceAsync()).ShouldBe(expectedBalance);
        await ShouldHoldInvariantsAsync();
    }

    /// <summary>AC 11 after a reversal of 0, while another lot is due.</summary>
    [Fact]
    public async Task AfterAReversalOfZero_EveryRepeatChangesNothing()
    {
        using var clock = factory.Clock.Freeze(Start);
        var a = await EarnAsync(1000, days: 3);
        var order = await SpendAsync(1000);
        await RestoreAsync(order);
        factory.Clock.Advance(TimeSpan.FromDays(8));
        await ReverseAsync(a);
        (await AmountsAsync("Reversed")).ShouldBe([0]);
        await EarnAsync(500, days: 1);
        await EarnAsync(1000, days: 90);
        factory.Clock.Advance(TimeSpan.FromDays(2));
        var before = await SnapshotAsync();

        await InTransactionAsync(l => l.AddPendingAsync([new(a, _customer, 1000)], Ct));
        await InTransactionAsync(l => l.GrantAsync([new(a, 90)], Ct));
        await InTransactionAsync(l => l.VoidPendingAsync([a], Ct));
        await ReverseAsync(a);
        await RestoreAsync(order);
        (await TrySpendAsync(order, 1000)).ShouldBeTrue();

        (await SnapshotAsync()).ShouldBe(before);
    }

    [Fact]
    public async Task ParallelReversalsOfZero_WriteOneRow()
    {
        using var clock = factory.Clock.Freeze(Start);
        var a = await EarnAsync(1000, days: 3);
        factory.Clock.Advance(TimeSpan.FromDays(4));

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ReverseAsync(a)));

        (await AmountsAsync("Reversed")).ShouldBe([0]);
        (await AmountsAsync("Expired")).ShouldBe([-1000]);
        (await BalanceAsync()).ShouldBe(0);
    }

    /// <summary>E10, then a reversal of A: the second restore must read the origin of a restored lot, the reversal both of A's restored lots.</summary>
    [Fact]
    public async Task E10_CreditRestoredTwice_KeepsTheFirstOrigin_AndIsFoundByAReversal()
    {
        using var clock = factory.Clock.Freeze(Start);
        var a = await EarnAsync(1000, days: 3);
        await RestoreAsync(await SpendAsync(1000));
        var second = await SpendAsync(700); // 300 of the first restore stay.
        factory.Clock.Advance(TimeSpan.FromDays(5));

        await RestoreAsync(second);

        (await RestoredAsync(second)).ShouldBe([(a, 700, 700, 7)]);
        await EarnAsync(1000, days: 90);
        factory.Clock.Advance(TimeSpan.FromDays(7));
        await ExpireDueLotsAsync();
        (await AmountsAsync("Expired")).ShouldBe([-300, -700], ignoreOrder: true);
        await ReverseAsync(a);
        (await BalanceAsync()).ShouldBe(1000);
        await ShouldHoldInvariantsAsync();
    }

    /// <summary>Several rewards of one customer in one call, each partly lapsed after a restore (A1 Team Lead suggestion 1).</summary>
    [Fact]
    public async Task SeveralRewardsReversedInOneCall_EachCountItsOwnLapsedCredit()
    {
        using var clock = factory.Clock.Freeze(Start);
        var a = await EarnAsync(600, days: 3);
        var b = await EarnAsync(500, days: 4);
        await RestoreAsync(await SpendAsync(800)); // A 600, B 200; B's own 300 lapse first.
        await EarnAsync(1000, days: 90);
        factory.Clock.Advance(TimeSpan.FromDays(5));
        await ExpireDueLotsAsync();
        (await SpendAsync(250)).ShouldNotBe(Guid.Empty); // From the restored lots.
        factory.Clock.Advance(TimeSpan.FromDays(3));
        await ExpireDueLotsAsync();
        (await BalanceAsync()).ShouldBe(1000);

        await InTransactionAsync(l => l.ReverseGrantedAsync([a, b], Ct));

        // Of 1100 granted, 300 + 550 lapsed: only the 250 in the second order are taken back.
        (await AmountsAsync("Expired")).Sum().ShouldBe(-850);
        (await AmountsAsync("Reversed")).Sum().ShouldBe(-250);
        (await BalanceAsync()).ShouldBe(750);
        await ShouldHoldInvariantsAsync();
    }

    /// <summary>No code writes credit without an expiry (D-065), but the column allows it, so the row is inserted here.</summary>
    [Fact]
    public async Task CreditWithoutExpiry_ComesBackWithoutExpiry_AndRepaysDebtLast()
    {
        using var clock = factory.Clock.Freeze(Start);
        var a = await EarnAsync(400, days: 30);
        var endless = Guid.CreateVersion7();
        await factory.ExecuteAsync(
            $"""
            INSERT INTO rewards.reward_ledger (id, customer_id, entry_type, amount, state, available_at, remaining_amount, source_type, source_id, created_at)
            VALUES (gen_random_uuid(), '{_customer}', 'Earned', 1000, 'Available', now(), 1000, 'CampaignReward', '{endless}', now());
            UPDATE rewards.reward_balances SET available = available + 1000 WHERE customer_id = '{_customer}';
            """);
        var order = await SpendAsync(1400);
        await ReverseAsync(a);
        (await BalanceAsync()).ShouldBe(-400);

        await RestoreAsync(order);

        (await RestoredAsync(order)).ShouldBe([(a, 400, 0, 30), (endless, 1000, 1000, null)]);
        (await BalanceAsync()).ShouldBe(1000);
        await ShouldHoldInvariantsAsync();
    }

    // AC 2
    [Fact]
    public async Task RepeatedRestore_LeavesTheSameRows()
    {
        var order = await EarnAndSpendAsync(1200);
        await RestoreAsync(order);
        var once = await SnapshotAsync();

        await RestoreAsync(order);
        await InTransactionAsync(async l =>
        {
            await l.RestoreSpendAsync(_customer, order, Ct);
            await l.RestoreSpendAsync(_customer, order, Ct);
        });

        (await SnapshotAsync()).ShouldBe(once);
    }

    [Fact]
    public async Task ParallelRestores_WriteOnce()
    {
        for (var round = 0; round < 5; round++)
        {
            var customer = new RewardRestoreTests(factory);
            var order = await customer.EarnAndSpendAsync(1200);

            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => customer.RestoreAsync(order)));

            (await customer.AmountsAsync("SpendReversed")).ShouldBe([500, 700], ignoreOrder: true);
            (await customer.BalanceAsync()).ShouldBe(1500);
            await customer.ShouldHoldInvariantsAsync();
        }
    }

    // AC 3
    [Fact]
    public async Task OrderWithoutSpentCredit_AndCustomerWithoutBalance_ChangeNothing()
    {
        await RestoreAsync(Guid.CreateVersion7());
        (await SnapshotAsync()).ShouldBeEmpty();

        using var clock = factory.Clock.Freeze(Start);
        await EarnAsync(1000, days: 3);
        var before = await SnapshotAsync();
        factory.Clock.Advance(TimeSpan.FromDays(4)); // The due lot is not expired by a call that stops.

        await RestoreAsync(Guid.CreateVersion7());

        (await SnapshotAsync()).ShouldBe(before);
    }

    // AC 5; AC 4 with the same numbers in both orders.
    [Fact]
    public async Task ParallelRestoreAndReverse_BothFinish_WithTheSameResultInAnyOrder()
    {
        for (var round = 0; round < 15; round++)
        {
            var customer = new RewardRestoreTests(factory);
            var order = await customer.EarnAndSpendAsync(1200);
            var earned = await customer.EarnAsync(400, days: 90);

            await Task.WhenAll(customer.RestoreAsync(order), customer.ReverseAsync(earned));

            (await customer.AmountsAsync("SpendReversed")).Sum().ShouldBe(1200);
            (await customer.AmountsAsync("Reversed")).ShouldBe([-400]);
            (await customer.BalanceAsync()).ShouldBe(1500);
            await customer.ShouldHoldInvariantsAsync();
        }
    }

    // AC 7
    [Fact]
    public async Task Restore_OutsideATransaction_Throws()
    {
        var order = await EarnAndSpendAsync(1200);
        var before = await SnapshotAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<IRewardLedger>();

        var ex = await Should.ThrowAsync<InvalidOperationException>(() => ledger.RestoreSpendAsync(_customer, order, Ct));

        ex.Message.ShouldContain("caller's transaction");
        (await SnapshotAsync()).ShouldBe(before);
    }

    [Fact]
    public async Task Restore_ForAnotherCustomer_Throws_AndChangesNothing()
    {
        var order = await EarnAndSpendAsync(1200);
        var other = new RewardRestoreTests(factory);
        await other.EarnAsync(100, days: 5);
        var before = (await SnapshotAsync()).Concat(await other.SnapshotAsync()).ToList();

        var ex = await Should.ThrowAsync<InvalidOperationException>(() => other.InTransactionAsync(l => l.RestoreSpendAsync(other._customer, order, Ct)));

        ex.Message.ShouldContain("another customer");
        (await SnapshotAsync()).Concat(await other.SnapshotAsync()).ShouldBe(before);
    }

    /// <summary>All operations in one DbContext, with restored rows tracked next to their origins, rolled back and then run again.</summary>
    [Fact]
    public async Task RolledBackRestore_LeavesNoRows_AndTheSameScopeCanTryAgain()
    {
        var order = await EarnAndSpendAsync(1200);
        var before = await SnapshotAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<IRewardLedger>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var (reward, second) = (Guid.CreateVersion7(), Guid.CreateVersion7());

        await using (await unitOfWork.BeginTransactionAsync(Ct))
        {
            await RunAllAsync();
        }

        (await SnapshotAsync()).ShouldBe(before);

        await using (var transaction = await unitOfWork.BeginTransactionAsync(Ct))
        {
            await RunAllAsync();
            await transaction.CommitAsync(Ct);
        }

        (await AmountsAsync("SpendReversed")).Sum().ShouldBe(1200 + 1500);
        (await BalanceAsync()).ShouldBe(1500);
        await ShouldHoldInvariantsAsync();

        async Task RunAllAsync()
        {
            await ledger.RestoreSpendAsync(_customer, order, Ct);
            (await ledger.TrySpendAsync(_customer, second, 1500, Ct)).ShouldBeTrue();
            await ledger.AddPendingAsync([new(reward, _customer, 300)], Ct);
            await ledger.GrantAsync([new(reward, 90)], Ct);
            await ledger.RestoreSpendAsync(_customer, second, Ct);
            await ledger.ReverseGrantedAsync([reward], Ct);
        }
    }

    /// <summary>Lots of 500 (3 days) and 1000 or more (20 days); returns the order that spent from them.</summary>
    private async Task<Guid> EarnAndSpendAsync(long amount)
    {
        await EarnAsync(500, days: 3);
        await EarnAsync(Math.Max(1000, amount - 500), days: 20);
        return await SpendAsync(amount);
    }

    /// <summary>Pending and granted at once; returns the reward id.</summary>
    private async Task<Guid> EarnAsync(long amount, int days)
    {
        var reward = Guid.CreateVersion7();
        await InTransactionAsync(async l =>
        {
            await l.AddPendingAsync([new(reward, _customer, amount)], Ct);
            await l.GrantAsync([new(reward, days)], Ct);
        });
        return reward;
    }

    private async Task<Guid> SpendAsync(long amount)
    {
        var order = Guid.CreateVersion7();
        (await TrySpendAsync(order, amount)).ShouldBeTrue();
        return order;
    }

    private async Task<bool> TrySpendAsync(Guid order, long amount)
    {
        var spent = false;
        await InTransactionAsync(async l => spent = await l.TrySpendAsync(_customer, order, amount, Ct));
        return spent;
    }

    private Task RestoreAsync(Guid order) => InTransactionAsync(l => l.RestoreSpendAsync(_customer, order, Ct));

    private Task ReverseAsync(Guid reward) => InTransactionAsync(l => l.ReverseGrantedAsync([reward], Ct));

    /// <summary>Any write stores the <c>Expired</c> rows of due lots.</summary>
    private Task ExpireDueLotsAsync() => InTransactionAsync(l => l.AddPendingAsync([new(Guid.CreateVersion7(), _customer, 1)], Ct));

    private async Task InTransactionAsync(Func<IRewardLedger, Task> run)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var transaction = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().BeginTransactionAsync(Ct);
        await run(scope.ServiceProvider.GetRequiredService<IRewardLedger>());
        await transaction.CommitAsync(Ct);
    }

    private async Task<long> BalanceAsync() =>
        (await factory.QueryAsync($"SELECT available FROM rewards.reward_balances WHERE customer_id = '{_customer}'", r => r.GetInt64(0))).Single();

    private Task<List<long>> AmountsAsync(string entryType) =>
        factory.QueryAsync($"SELECT amount FROM rewards.reward_ledger WHERE customer_id = '{_customer}' AND entry_type = '{entryType}'", r => r.GetInt64(0));

    /// <summary>
    /// What the order gave back, earliest expiry first. The origin is shown as its reward id (or its own id when it is an
    /// adjustment), the expiry in days after the restore.
    /// </summary>
    private Task<List<(Guid Origin, long Amount, long Remaining, double? Days)>> RestoredAsync(Guid order) => factory.QueryAsync(
        $"""
        SELECT CASE WHEN o.source_type = 'CampaignReward' THEN o.source_id ELSE o.id END, l.amount, l.remaining_amount,
               (extract(epoch FROM l.expires_at - l.available_at) / 86400)::float8
        FROM rewards.reward_ledger l JOIN rewards.reward_ledger o ON o.id = l.origin_entry_id
        WHERE l.source_type = 'Order' AND l.source_id = '{order}' AND l.entry_type = 'SpendReversed' AND l.state = 'Available'
          AND l.customer_id = '{_customer}'
        ORDER BY l.expires_at NULLS LAST
        """,
        r => (r.GetGuid(0), r.GetInt64(1), r.GetInt64(2), r.IsDBNull(3) ? (double?)null : r.GetDouble(3)));

    /// <summary>Every column of every row of the customer in the three tables.</summary>
    private Task<List<string>> SnapshotAsync() => factory.QueryAsync(
        $"""
        SELECT l::text FROM rewards.reward_ledger l WHERE customer_id = '{_customer}'
        UNION ALL SELECT b::text FROM rewards.reward_balances b WHERE customer_id = '{_customer}'
        UNION ALL SELECT a::text FROM rewards.reward_spend_allocations a JOIN rewards.reward_ledger s ON s.id = a.spend_entry_id WHERE s.customer_id = '{_customer}'
        ORDER BY 1
        """,
        r => r.GetString(0));

    private async Task ShouldHoldInvariantsAsync()
    {
        var row = (await factory.QueryAsync(
            $"""
            SELECT b.available,
                   (sum(l.amount) FILTER (WHERE l.state = 'Available'))::bigint,
                   coalesce(sum(l.remaining_amount), 0)::bigint,
                   coalesce(-sum(l.amount) FILTER (WHERE l.entry_type IN ('Spent', 'SpendReversed')), 0)::bigint
            FROM rewards.reward_balances b JOIN rewards.reward_ledger l ON l.customer_id = b.customer_id
            WHERE b.customer_id = '{_customer}' GROUP BY b.customer_id
            """,
            r => (Balance: r.GetInt64(0), Ledger: r.GetInt64(1), Remaining: r.GetInt64(2), InOrders: r.GetInt64(3)))).Single();

        row.Balance.ShouldBe(row.Ledger);
        row.Remaining.ShouldBe(Math.Max(0, row.Balance));
        Math.Max(0, -row.Balance).ShouldBeLessThanOrEqualTo(row.InOrders);

        var halfRestored = await factory.QueryAsync(
            $"""
            SELECT source_id FROM rewards.reward_ledger WHERE customer_id = '{_customer}' AND entry_type IN ('Spent', 'SpendReversed')
            GROUP BY source_id HAVING count(*) > 1 AND sum(amount) <> 0
            """,
            r => r.GetGuid(0));
        halfRestored.ShouldBeEmpty();
    }
}
