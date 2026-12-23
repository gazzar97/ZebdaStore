using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Rewards.Jobs;

/// <summary>
/// Daily: compares <c>reward_balances</c>, the lots and the allocations with the ledger and reports every difference (05 §3.7).
/// It never changes data. Each check is one statement, so it sees one consistent state while others write.
/// </summary>
public sealed partial class ReconcileRewardBalancesJob(ZebdaDbContext dbContext, ILogger<ReconcileRewardBalancesJob> logger)
{
    public const string JobId = "rewards.reconcile-balances";

    /// <summary>Findings logged one by one; the total is always complete.</summary>
    public const int MaxLoggedFindings = 50;

    /// <summary>Statements returning <c>customer_id</c>, <c>check_name</c>, <c>expected</c> and <c>actual</c> for every difference.</summary>
    private static readonly string[] Checks =
    [
        // The balance row against the sums of the ledger. A ledger row without a balance row is one finding.
        """
        SELECT coalesce(b.customer_id, l.customer_id) AS customer_id, c.check_name, c.expected, c.actual
        FROM (
            SELECT customer_id,
                   coalesce(sum(amount) FILTER (WHERE state = 'Available'), 0)::bigint AS available,
                   coalesce(sum(amount) FILTER (WHERE state = 'Pending'), 0)::bigint AS pending
            FROM rewards.reward_ledger GROUP BY customer_id) l
        FULL JOIN rewards.reward_balances b ON b.customer_id = l.customer_id
        CROSS JOIN LATERAL (VALUES
            ('balance-row', 1::bigint, CASE WHEN b.customer_id IS NULL THEN 0 ELSE 1 END::bigint),
            ('available', coalesce(l.available, 0), coalesce(b.available, l.available)),
            ('pending', coalesce(l.pending, 0), coalesce(b.pending, l.pending))) c (check_name, expected, actual)
        WHERE c.expected <> c.actual
        """,

        // The lots hold exactly the positive balance, also when a lot is due and the expiry job has not run yet.
        """
        SELECT b.customer_id, 'lots' AS check_name, greatest(0, b.available) AS expected, coalesce(l.remaining, 0) AS actual
        FROM rewards.reward_balances b
        LEFT JOIN (SELECT customer_id, sum(remaining_amount)::bigint AS remaining FROM rewards.reward_ledger GROUP BY customer_id) l
            ON l.customer_id = b.customer_id
        WHERE greatest(0, b.available) <> coalesce(l.remaining, 0)
        """,

        // Debt is at most the credit in orders; expected is that limit.
        """
        SELECT b.customer_id, 'debt' AS check_name, coalesce(l.in_orders, 0) AS expected, -b.available AS actual
        FROM rewards.reward_balances b
        LEFT JOIN (
            SELECT customer_id, -sum(amount)::bigint AS in_orders FROM rewards.reward_ledger
            WHERE entry_type IN ('Spent', 'SpendReversed') GROUP BY customer_id) l ON l.customer_id = b.customer_id
        WHERE -b.available > coalesce(l.in_orders, 0)
        """,

        // A lot has at most what its allocations and its Expired row left; expected is that limit. Repaid debt and reversals also
        // take from lots, without an allocation.
        """
        SELECT l.customer_id, 'lot' AS check_name, l.amount - coalesce(a.taken, 0) - coalesce(e.expired, 0) AS expected, l.remaining_amount AS actual
        FROM rewards.reward_ledger l
        LEFT JOIN (SELECT lot_entry_id, sum(amount)::bigint AS taken FROM rewards.reward_spend_allocations GROUP BY lot_entry_id) a ON a.lot_entry_id = l.id
        LEFT JOIN (SELECT source_id, -sum(amount)::bigint AS expired FROM rewards.reward_ledger WHERE entry_type = 'Expired' GROUP BY source_id) e ON e.source_id = l.id
        WHERE l.remaining_amount > l.amount - coalesce(a.taken, 0) - coalesce(e.expired, 0)
        """,

        // A spend or a deduction is completely covered by its allocations.
        """
        SELECT l.customer_id, 'allocations' AS check_name, -l.amount AS expected, coalesce(a.taken, 0) AS actual
        FROM rewards.reward_ledger l
        LEFT JOIN (SELECT spend_entry_id, sum(amount)::bigint AS taken FROM rewards.reward_spend_allocations GROUP BY spend_entry_id) a ON a.spend_entry_id = l.id
        WHERE (l.entry_type = 'Spent' OR (l.entry_type = 'Adjustment' AND l.amount < 0)) AND coalesce(a.taken, 0) <> -l.amount
        """,

        // An order gave back nothing or everything it spent.
        """
        SELECT r.customer_id, 'restored' AS check_name, coalesce(-s.amount, 0) AS expected, r.restored AS actual
        FROM (
            SELECT customer_id, source_id, sum(amount)::bigint AS restored FROM rewards.reward_ledger
            WHERE entry_type = 'SpendReversed' GROUP BY customer_id, source_id) r
        LEFT JOIN rewards.reward_ledger s ON s.entry_type = 'Spent' AND s.source_type = 'Order' AND s.source_id = r.source_id AND s.customer_id = r.customer_id
        WHERE r.restored <> coalesce(-s.amount, 0)
        """,
    ];

    /// <summary>Returns the number of findings.</summary>
    public async Task<long> RunAsync(CancellationToken cancellationToken)
    {
        var (total, logged) = (0L, 0);
        foreach (var check in Checks)
        {
            var findings = await FindAsync(check, cancellationToken);
            total += findings.Count == 0 ? 0 : findings[0].Total;
            foreach (var finding in findings.Take(MaxLoggedFindings - logged))
            {
                LogFinding(logger, finding.CustomerId, finding.CheckName, finding.Expected, finding.Actual);
                logged++;
            }
        }

        if (total == 0)
        {
            LogClean(logger);
        }
        else
        {
            LogTotal(logger, total);
        }

        return total;
    }

    /// <summary>The first findings of a check, each with the number of all its findings.</summary>
    private Task<List<Finding>> FindAsync(string check, CancellationToken cancellationToken)
    {
        // Only constants of this class reach the statement.
        var sql = $"SELECT f.*, count(*) OVER () AS total FROM ({check}) f ORDER BY f.customer_id, f.check_name LIMIT {MaxLoggedFindings}";
        return dbContext.Database.SqlQueryRaw<Finding>(sql).ToListAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Reward ledger check {Check} failed for customer {CustomerId}: expected {Expected}, actual {Actual}")]
    private static partial void LogFinding(ILogger logger, Guid customerId, string check, long expected, long actual);

    [LoggerMessage(Level = LogLevel.Error, Message = "Reward ledger reconciliation found {Total} differences; nothing was changed")]
    private static partial void LogTotal(ILogger logger, long total);

    [LoggerMessage(Level = LogLevel.Information, Message = "Reward ledger reconciliation found no differences")]
    private static partial void LogClean(ILogger logger);

    private sealed record Finding(Guid CustomerId, string CheckName, long Expected, long Actual, long Total);
}
