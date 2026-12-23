using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Zebda.Application.Abstractions;
using Zebda.Application.Rewards.Contracts;

namespace Zebda.Api.IntegrationTests.Infrastructure;

/// <summary>Reward credit through <see cref="IRewardLedger"/>, each call in its own transaction (P5 A3b).</summary>
public static class RewardTestHelpers
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Pending and granted at once; returns the reward id.</summary>
    public static async Task<Guid> GiveCreditAsync(this ZebdaApiFactory factory, Guid customerId, long amount, int days = 90)
    {
        var reward = await factory.AddPendingCreditAsync(customerId, amount);
        await factory.InLedgerAsync(l => l.GrantAsync([new(reward, days)], Ct));
        return reward;
    }

    public static async Task<Guid> AddPendingCreditAsync(this ZebdaApiFactory factory, Guid customerId, long amount)
    {
        var reward = Guid.CreateVersion7();
        await factory.InLedgerAsync(l => l.AddPendingAsync([new(reward, customerId, amount)], Ct));
        return reward;
    }

    public static Task ReverseCreditAsync(this ZebdaApiFactory factory, Guid reward) =>
        factory.InLedgerAsync(l => l.ReverseGrantedAsync([reward], Ct));

    public static async Task InLedgerAsync(this ZebdaApiFactory factory, Func<IRewardLedger, Task> run)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await using var transaction = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().BeginTransactionAsync(Ct);
        await run(scope.ServiceProvider.GetRequiredService<IRewardLedger>());
        await transaction.CommitAsync(Ct);
    }

    /// <summary>Type and amount of the customer's rows, oldest first.</summary>
    public static Task<List<(string Type, long Amount)>> CreditRowsAsync(this ZebdaApiFactory factory, Guid customerId) =>
        factory.QueryAsync(
            $"SELECT entry_type, amount FROM rewards.reward_ledger WHERE customer_id = '{customerId}' ORDER BY created_at, id",
            r => (r.GetString(0), r.GetInt64(1)));

    /// <summary><c>POST /admin/customers/{id}/rewards/adjustments</c> (P5 A4a).</summary>
    public static Task<HttpResponseMessage> AdjustAsync(this HttpClient admin, Guid customerId, long amount, string? reason = "تعويض عن تأخير", Guid? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/admin/customers/{customerId}/rewards/adjustments") { Content = JsonContent.Create(new { amount, reason }) };
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString());
        return admin.SendAsync(request, Ct);
    }

    public static async Task<JsonElement> AdminLedgerAsync(this HttpClient admin, Guid customerId, string query = "")
    {
        var response = await admin.GetAsync($"/api/v1/admin/customers/{customerId}/rewards/ledger{query}", Ct);
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.JsonAsync();
    }

    /// <summary>What is left of each lot of the customer, by the reward, order or key it came from, in spend order.</summary>
    public static Task<List<(Guid Source, long Remaining)>> LotsAsync(this ZebdaApiFactory factory, Guid customerId) =>
        factory.QueryAsync(
            $"SELECT source_id, remaining_amount FROM rewards.reward_ledger WHERE customer_id = '{customerId}' AND remaining_amount IS NOT NULL ORDER BY expires_at, available_at, id",
            r => (r.GetGuid(0), r.GetInt64(1)));

    public static async Task<long> BalanceAsync(this ZebdaApiFactory factory, Guid customerId) =>
        (await factory.QueryAsync($"SELECT available FROM rewards.reward_balances WHERE customer_id = '{customerId}'", r => r.GetInt64(0))).Single();

    /// <summary>Every column of every row of the customer in the three tables.</summary>
    public static Task<List<string>> CreditSnapshotAsync(this ZebdaApiFactory factory, Guid customerId) => factory.QueryAsync(
        $"""
        SELECT l::text FROM rewards.reward_ledger l WHERE customer_id = '{customerId}'
        UNION ALL SELECT b::text FROM rewards.reward_balances b WHERE customer_id = '{customerId}'
        UNION ALL SELECT a::text FROM rewards.reward_spend_allocations a JOIN rewards.reward_ledger s ON s.id = a.spend_entry_id WHERE s.customer_id = '{customerId}'
        ORDER BY 1
        """,
        r => r.GetString(0));

    /// <summary>
    /// The A3a invariants, that every spend and deduction is covered by allocations (A4a), and that ledger and orders agree: every order spent exactly its <c>credit_applied</c>, and nothing was
    /// spent for an order that does not exist.
    /// </summary>
    public static async Task ShouldHoldCreditInvariantsAsync(this ZebdaApiFactory factory, Guid customerId)
    {
        await factory.ShouldHoldLedgerInvariantsAsync(customerId);

        (await factory.QueryAsync(
                $"""
                SELECT coalesce(o.id, l.source_id)
                FROM (SELECT * FROM ordering.orders WHERE customer_id = '{customerId}') o
                FULL JOIN (SELECT * FROM rewards.reward_ledger WHERE customer_id = '{customerId}' AND entry_type = 'Spent') l ON l.source_id = o.id
                WHERE o.id IS NULL OR o.credit_applied <> coalesce(-l.amount, 0)
                """,
                r => r.GetGuid(0)))
            .ShouldBeEmpty();
    }

    /// <summary>The ledger part of <see cref="ShouldHoldCreditInvariantsAsync"/>, for spends without a real order.</summary>
    public static async Task ShouldHoldLedgerInvariantsAsync(this ZebdaApiFactory factory, Guid customerId)
    {
        var row = (await factory.QueryAsync(
            $"""
            SELECT b.available,
                   coalesce(sum(l.amount) FILTER (WHERE l.state = 'Available'), 0)::bigint,
                   coalesce(sum(l.remaining_amount), 0)::bigint,
                   coalesce(-sum(l.amount) FILTER (WHERE l.entry_type IN ('Spent', 'SpendReversed')), 0)::bigint
            FROM rewards.reward_balances b JOIN rewards.reward_ledger l ON l.customer_id = b.customer_id
            WHERE b.customer_id = '{customerId}' GROUP BY b.customer_id
            """,
            r => (Balance: r.GetInt64(0), Ledger: r.GetInt64(1), Remaining: r.GetInt64(2), InOrders: r.GetInt64(3)))).Single();
        row.Balance.ShouldBe(row.Ledger);
        row.Remaining.ShouldBe(Math.Max(0, row.Balance));
        Math.Max(0, -row.Balance).ShouldBeLessThanOrEqualTo(row.InOrders);

        (await factory.QueryAsync(
                $"""
                SELECT l.id FROM rewards.reward_ledger l LEFT JOIN rewards.reward_spend_allocations a ON a.spend_entry_id = l.id
                WHERE l.customer_id = '{customerId}' AND (l.entry_type = 'Spent' OR (l.entry_type = 'Adjustment' AND l.amount < 0))
                GROUP BY l.id HAVING coalesce(sum(a.amount), 0) <> -l.amount
                """,
                r => r.GetGuid(0)))
            .ShouldBeEmpty();
    }
}
