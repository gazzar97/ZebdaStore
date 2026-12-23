using Microsoft.Extensions.DependencyInjection;
using Zebda.Api.IntegrationTests.Infrastructure;
using Zebda.Application.Abstractions;
using Zebda.Application.Rewards.Contracts;

namespace Zebda.Api.IntegrationTests.Rewards;

/// <summary>P5 A1: <see cref="IRewardLedger"/> on PostgreSQL (AC 2, 4, 5, 8–13). Every test uses new customer ids.</summary>
[Collection(ApiCollection.Name)]
public class RewardLedgerTests(ZebdaApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static TheoryData<string> Operations => ["AddPending", "Grant", "Void", "Reverse", "Spend"];

    [Fact]
    public async Task PendingThenGrant_StoresBalanceAndExactExpiry()
    {
        var (customer, reward) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        using var clock = factory.Clock.Freeze(new DateTimeOffset(2026, 12, 22, 9, 30, 15, TimeSpan.Zero).AddTicks(1234567));

        await InTransactionAsync(l => l.AddPendingAsync([new(reward, customer, 2000)], Ct));
        (await BalanceAsync(customer)).ShouldBe((0, 2000));
        await InTransactionAsync(l => l.GrantAsync([new(reward, 90)], Ct));

        (await BalanceAsync(customer)).ShouldBe((2000, 0));
        var exact = await factory.QueryAsync(
            $"SELECT expires_at - available_at = interval '90 days' AND remaining_amount = 2000 FROM rewards.reward_ledger WHERE customer_id = '{customer}'",
            r => r.GetBoolean(0));
        exact.ShouldBe([true]);
        await ShouldHoldInvariantsAsync(customer);
    }

    [Fact]
    public async Task Spend_StoresAllocations_AndRefusedSpend_LeavesEveryTableUnchanged()
    {
        var customer = Guid.CreateVersion7();
        await EarnAsync(customer, 1000, days: 30);
        await EarnAsync(customer, 500, days: 5);

        (await SpendAsync(customer, Guid.CreateVersion7(), 700)).ShouldBeTrue();

        (await AllocationsAsync(customer)).ShouldBe([500, 200], ignoreOrder: true);
        (await BalanceAsync(customer)).ShouldBe((800, 0));
        var before = await SnapshotAsync(customer);

        (await SpendAsync(customer, Guid.CreateVersion7(), 801)).ShouldBeFalse();

        (await SnapshotAsync(customer)).ShouldBe(before);
        await ShouldHoldInvariantsAsync(customer);
    }

    [Fact]
    public async Task Spend_ForACustomerWithoutCredit_ReturnsFalse_AndCreatesNoBalanceRow()
    {
        var customer = Guid.CreateVersion7();

        (await SpendAsync(customer, Guid.CreateVersion7(), 1)).ShouldBeFalse();

        (await SnapshotAsync(customer)).ShouldBeEmpty();
    }

    [Fact]
    public async Task ExpiredLot_IsNotSpendable_AndTheNextWriteStoresItsExpiredRow()
    {
        var customer = Guid.CreateVersion7();
        await EarnAsync(customer, 500, days: 5);
        await EarnAsync(customer, 1000, days: 30);
        using var clock = factory.Clock.Travel(TimeSpan.FromDays(6));

        (await SpendAsync(customer, Guid.CreateVersion7(), 1001)).ShouldBeFalse();
        (await SpendAsync(customer, Guid.CreateVersion7(), 1000)).ShouldBeTrue();

        (await AmountsAsync(customer, "Expired")).ShouldBe([-500]);
        (await BalanceAsync(customer)).ShouldBe((0, 0));
        await ShouldHoldInvariantsAsync(customer);
    }

    /// <summary>The <c>Expired</c> row comes from an earlier transaction, so the reversal must read it from the database.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(600, -600)]
    public async Task Reverse_AfterTheExpiryWasCommitted_TakesBackOnlyWhatWasSpent(long spent, long expected)
    {
        var customer = Guid.CreateVersion7();
        var reward = await EarnAsync(customer, 1000, days: 5);
        if (spent > 0)
        {
            (await SpendAsync(customer, Guid.CreateVersion7(), spent)).ShouldBeTrue();
        }

        using var clock = factory.Clock.Travel(TimeSpan.FromDays(6));
        await InTransactionAsync(l => l.AddPendingAsync([new(Guid.CreateVersion7(), customer, 50)], Ct));
        (await AmountsAsync(customer, "Expired")).ShouldBe([spent - 1000]);

        await InTransactionAsync(l => l.ReverseGrantedAsync([reward], Ct));

        (await BalanceAsync(customer)).ShouldBe((expected, 50));
        (await AmountsAsync(customer, "Reversed")).ShouldBe([-spent]);
        await ShouldHoldInvariantsAsync(customer);
        var once = await SnapshotAsync(customer);
        await InTransactionAsync(l => l.ReverseGrantedAsync([reward], Ct));
        (await SnapshotAsync(customer)).ShouldBe(once);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task RepeatedOperation_LeavesTheSameRows(string operation)
    {
        var scenario = await PrepareAsync(operation);
        await InTransactionAsync(scenario.Run);
        var once = await SnapshotAsync(scenario.Customer);

        await InTransactionAsync(scenario.Run);
        await InTransactionAsync(async l =>
        {
            await scenario.Run(l);
            await scenario.Run(l);
        });

        (await SnapshotAsync(scenario.Customer)).ShouldBe(once);
        await ShouldHoldInvariantsAsync(scenario.Customer);
    }

    [Theory]
    [MemberData(nameof(Operations))]
    public async Task ConcurrentRepeats_WriteOnce(string operation)
    {
        for (var round = 0; round < 5; round++)
        {
            var scenario = await PrepareAsync(operation);
            var before = await CountAsync(scenario.Customer);

            await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => InTransactionAsync(scenario.Run)));

            // Grant updates the pending row; every other operation appends exactly one.
            (await CountAsync(scenario.Customer)).ShouldBe(operation == "Grant" ? before : before + 1);
            (await BalanceAsync(scenario.Customer)).ShouldBe(scenario.Expected);
            await ShouldHoldInvariantsAsync(scenario.Customer);
        }
    }

    [Fact]
    public async Task GrantAfterVoid_AndVoidAfterGrant_CreateNoSpendableCredit()
    {
        var customer = Guid.CreateVersion7();
        var (voided, granted) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        await InTransactionAsync(l => l.AddPendingAsync([new(voided, customer, 1000), new(granted, customer, 300)], Ct));
        await InTransactionAsync(l => l.VoidPendingAsync([voided], Ct));
        await InTransactionAsync(l => l.GrantAsync([new(granted, 90)], Ct));
        var before = await SnapshotAsync(customer);

        await InTransactionAsync(l => l.GrantAsync([new(voided, 90)], Ct));
        await InTransactionAsync(l => l.VoidPendingAsync([granted], Ct));

        (await SnapshotAsync(customer)).ShouldBe(before);
        (await BalanceAsync(customer)).ShouldBe((300, 0));
        (await SpendAsync(customer, Guid.CreateVersion7(), 301)).ShouldBeFalse();
    }

    [Fact]
    public async Task ParallelGrantAndVoid_EndInExactlyOneOfThem()
    {
        for (var round = 0; round < 10; round++)
        {
            var (customer, reward) = (Guid.CreateVersion7(), Guid.CreateVersion7());
            await InTransactionAsync(l => l.AddPendingAsync([new(reward, customer, 100)], Ct));

            await Task.WhenAll(
                InTransactionAsync(l => l.GrantAsync([new(reward, 90)], Ct)),
                InTransactionAsync(l => l.VoidPendingAsync([reward], Ct)));

            var voided = (await AmountsAsync(customer, "Reversed")).Count;
            (await BalanceAsync(customer)).ShouldBe((voided == 1 ? 0 : 100, 0));
            await ShouldHoldInvariantsAsync(customer);
        }
    }

    [Fact]
    public async Task TwentyParallelSpends_NeverSpendMoreThanTheBalance()
    {
        var customer = Guid.CreateVersion7();
        await EarnAsync(customer, 600, days: 5);
        await EarnAsync(customer, 400, days: 30);

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => SpendAsync(customer, Guid.CreateVersion7(), 100)));

        results.Count(spent => spent).ShouldBe(10);
        (await BalanceAsync(customer)).ShouldBe((0, 0));
        (await AmountsAsync(customer, "Spent")).ShouldBe(Enumerable.Repeat(-100L, 10));
        await ShouldHoldInvariantsAsync(customer);
    }

    [Fact]
    public async Task OppositeInputOrder_DoesNotDeadlock()
    {
        for (var round = 0; round < 25; round++)
        {
            var customers = Enumerable.Range(0, 6).Select(_ => Guid.CreateVersion7()).ToList();
            var first = customers.Select(c => new PendingCredit(Guid.CreateVersion7(), c, 100)).ToList();
            var second = customers.Select(c => new PendingCredit(Guid.CreateVersion7(), c, 50)).Reverse().ToList();

            await Task.WhenAll(
                InTransactionAsync(l => l.AddPendingAsync(first, Ct)),
                InTransactionAsync(l => l.AddPendingAsync(second, Ct)));
            await Task.WhenAll(
                InTransactionAsync(l => l.GrantAsync(first.Select(c => new CreditGrant(c.CampaignRewardId, 90)).ToList(), Ct)),
                InTransactionAsync(l => l.VoidPendingAsync(second.Select(c => c.CampaignRewardId).ToList(), Ct)));

            foreach (var customer in customers)
            {
                (await BalanceAsync(customer)).ShouldBe((100, 0));
            }
        }
    }

    [Fact]
    public async Task EveryMethod_ThrowsOutsideATransaction_EvenWithoutItems()
    {
        var (customer, reward) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        await using var scope = factory.Services.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<IRewardLedger>();

        Func<Task>[] calls =
        [
            () => ledger.AddPendingAsync([new(reward, customer, 100)], Ct),
            () => ledger.AddPendingAsync([], Ct),
            () => ledger.GrantAsync([new(reward, 90)], Ct),
            () => ledger.GrantAsync([], Ct),
            () => ledger.VoidPendingAsync([reward], Ct),
            () => ledger.VoidPendingAsync([], Ct),
            () => ledger.ReverseGrantedAsync([reward], Ct),
            () => ledger.ReverseGrantedAsync([], Ct),
            () => ledger.TrySpendAsync(customer, Guid.CreateVersion7(), 100, Ct),
        ];
        foreach (var call in calls)
        {
            (await Should.ThrowAsync<InvalidOperationException>(call)).Message.ShouldContain("caller's transaction");
        }

        (await SnapshotAsync(customer)).ShouldBeEmpty();
    }

    [Fact]
    public async Task RolledBackTransaction_LeavesNoRows_AndTheSameScopeCanTryAgain()
    {
        var (customer, reward) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        await using var scope = factory.Services.CreateAsyncScope();
        var ledger = scope.ServiceProvider.GetRequiredService<IRewardLedger>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        await using (await unitOfWork.BeginTransactionAsync(Ct))
        {
            await RunAllAsync();
        }

        (await SnapshotAsync(customer)).ShouldBeEmpty();

        // The rows tracked from the rolled-back attempt must not leak into the next one.
        await using (var transaction = await unitOfWork.BeginTransactionAsync(Ct))
        {
            await RunAllAsync();
            await transaction.CommitAsync(Ct);
        }

        (await BalanceAsync(customer)).ShouldBe((-400, 0));
        await ShouldHoldInvariantsAsync(customer);

        async Task RunAllAsync()
        {
            await ledger.AddPendingAsync([new(reward, customer, 1000)], Ct);
            await ledger.GrantAsync([new(reward, 90)], Ct);
            (await ledger.TrySpendAsync(customer, Guid.CreateVersion7(), 400, Ct)).ShouldBeTrue();
            await ledger.ReverseGrantedAsync([reward], Ct);
        }
    }

    [Fact]
    public async Task UnknownReward_Throws_AndTheKnownOnesAreNotWritten()
    {
        var (customer, known, unknown) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        await InTransactionAsync(l => l.AddPendingAsync([new(known, customer, 100)], Ct));
        var before = await SnapshotAsync(customer);

        await Should.ThrowAsync<InvalidOperationException>(() => InTransactionAsync(l => l.GrantAsync([new(known, 90), new(unknown, 90)], Ct)));
        await Should.ThrowAsync<InvalidOperationException>(() => InTransactionAsync(l => l.VoidPendingAsync([known, unknown], Ct)));
        await Should.ThrowAsync<InvalidOperationException>(() => InTransactionAsync(l => l.ReverseGrantedAsync([known, unknown], Ct)));

        (await SnapshotAsync(customer)).ShouldBe(before);
    }

    [Fact]
    public async Task CreditReader_ReportsWhatCanBeSpentNow()
    {
        using var clock = factory.Clock.Freeze(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));
        var (customer, waiting) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        (await ReadAsync(customer)).ShouldBe(new RewardBalance(0, 0));

        await EarnAsync(Guid.CreateVersion7(), 7000, days: 90);
        var reward = await EarnAsync(customer, 1000, days: 90);
        await EarnAsync(customer, 500, days: 5);
        await InTransactionAsync(l => l.AddPendingAsync([new(waiting, customer, 200)], Ct));
        (await ReadAsync(customer)).ShouldBe(new RewardBalance(1500, 200));

        factory.Clock.Advance(TimeSpan.FromDays(5) - TimeSpan.FromSeconds(1));
        (await ReadAsync(customer)).ShouldBe(new RewardBalance(1500, 200));

        // Expired at this moment, although no Expired row exists and the stored balance still includes it.
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        (await BalanceAsync(customer)).ShouldBe((1500, 200));
        (await ReadAsync(customer)).ShouldBe(new RewardBalance(1000, 200));
        (await SpendAsync(customer, Guid.CreateVersion7(), 1001)).ShouldBeFalse();
        (await SpendAsync(customer, Guid.CreateVersion7(), 1000)).ShouldBeTrue();

        // In debt: never negative.
        await InTransactionAsync(l => l.ReverseGrantedAsync([reward], Ct));
        (await BalanceAsync(customer)).ShouldBe((-1000, 200));
        (await ReadAsync(customer)).ShouldBe(new RewardBalance(0, 200));
    }

    private async Task<RewardBalance> ReadAsync(Guid customer)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IRewardCreditReader>();
        var balance = await reader.GetBalanceAsync(customer, Ct);
        (await reader.GetAvailableAsync(customer, Ct)).ShouldBe(balance.Available);
        return balance;
    }

    /// <summary>A customer just before <paramref name="operation"/>, and the balance expected after it ran once.</summary>
    private async Task<Scenario> PrepareAsync(string operation)
    {
        var (customer, reward, order) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        if (operation != "AddPending")
        {
            await InTransactionAsync(l => l.AddPendingAsync([new(reward, customer, 1000)], Ct));
        }

        if (operation is "Reverse" or "Spend")
        {
            await InTransactionAsync(l => l.GrantAsync([new(reward, 90)], Ct));
        }

        return operation switch
        {
            "AddPending" => new(customer, (0, 1000), l => l.AddPendingAsync([new(reward, customer, 1000)], Ct)),
            "Grant" => new(customer, (1000, 0), l => l.GrantAsync([new(reward, 90)], Ct)),
            "Void" => new(customer, (0, 0), l => l.VoidPendingAsync([reward], Ct)),
            "Reverse" => new(customer, (0, 0), l => l.ReverseGrantedAsync([reward], Ct)),
            _ => new(customer, (300, 0), async l => (await l.TrySpendAsync(customer, order, 700, Ct)).ShouldBeTrue()),
        };
    }

    private async Task<Guid> EarnAsync(Guid customer, long amount, int days)
    {
        var reward = Guid.CreateVersion7();
        await InTransactionAsync(async l =>
        {
            await l.AddPendingAsync([new(reward, customer, amount)], Ct);
            await l.GrantAsync([new(reward, days)], Ct);
        });
        return reward;
    }

    private async Task<bool> SpendAsync(Guid customer, Guid order, long amount)
    {
        var spent = false;
        await InTransactionAsync(async l => spent = await l.TrySpendAsync(customer, order, amount, Ct));
        return spent;
    }

    private async Task InTransactionAsync(Func<IRewardLedger, Task> run)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var transaction = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().BeginTransactionAsync(Ct);
        await run(scope.ServiceProvider.GetRequiredService<IRewardLedger>());
        await transaction.CommitAsync(Ct);
    }

    private async Task<(long Available, long Pending)> BalanceAsync(Guid customer) =>
        (await factory.QueryAsync(
            $"SELECT available, pending FROM rewards.reward_balances WHERE customer_id = '{customer}'",
            r => (r.GetInt64(0), r.GetInt64(1)))).Single();

    private Task<List<long>> AmountsAsync(Guid customer, string entryType) =>
        factory.QueryAsync($"SELECT amount FROM rewards.reward_ledger WHERE customer_id = '{customer}' AND entry_type = '{entryType}'", r => r.GetInt64(0));

    private Task<List<long>> AllocationsAsync(Guid customer) => factory.QueryAsync(
        $"SELECT a.amount FROM rewards.reward_spend_allocations a JOIN rewards.reward_ledger l ON l.id = a.spend_entry_id WHERE l.customer_id = '{customer}'",
        r => r.GetInt64(0));

    private async Task<int> CountAsync(Guid customer) =>
        (await factory.QueryAsync($"SELECT count(*)::int FROM rewards.reward_ledger WHERE customer_id = '{customer}'", r => r.GetInt32(0))).Single();

    /// <summary>Every column of every row of the customer in the three tables.</summary>
    private Task<List<string>> SnapshotAsync(Guid customer) => factory.QueryAsync(
        $"""
        SELECT l::text FROM rewards.reward_ledger l WHERE customer_id = '{customer}'
        UNION ALL SELECT b::text FROM rewards.reward_balances b WHERE customer_id = '{customer}'
        UNION ALL SELECT a::text FROM rewards.reward_spend_allocations a JOIN rewards.reward_ledger s ON s.id = a.spend_entry_id WHERE s.customer_id = '{customer}'
        ORDER BY 1
        """,
        r => r.GetString(0));

    private async Task ShouldHoldInvariantsAsync(Guid customer)
    {
        var row = (await factory.QueryAsync(
            $"""
            SELECT b.available, b.pending,
                   coalesce(sum(l.amount) FILTER (WHERE l.state = 'Available'), 0)::bigint,
                   coalesce(sum(l.amount) FILTER (WHERE l.state = 'Pending'), 0)::bigint,
                   coalesce(sum(l.remaining_amount), 0)::bigint
            FROM rewards.reward_balances b JOIN rewards.reward_ledger l ON l.customer_id = b.customer_id
            WHERE b.customer_id = '{customer}' GROUP BY b.customer_id
            """,
            r => (Available: r.GetInt64(0), Pending: r.GetInt64(1), LedgerAvailable: r.GetInt64(2), LedgerPending: r.GetInt64(3), Remaining: r.GetInt64(4)))).Single();

        row.Available.ShouldBe(row.LedgerAvailable);
        row.Pending.ShouldBe(row.LedgerPending);
        row.Remaining.ShouldBe(Math.Max(0, row.Available));
    }

    private sealed record Scenario(Guid Customer, (long Available, long Pending) Expected, Func<IRewardLedger, Task> Run);
}
