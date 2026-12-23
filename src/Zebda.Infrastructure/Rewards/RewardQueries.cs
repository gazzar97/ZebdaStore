using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Zebda.Application.Common.Paging;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Domain.Rewards;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Rewards;

/// <summary><see cref="IRewardQueries"/>: untracked projections of one customer's rows.</summary>
internal sealed class RewardQueries(ZebdaDbContext dbContext) : IRewardQueries
{
    public async Task<IReadOnlyList<ExpiringCreditRow>> GetExpiringAsync(
        Guid customerId, DateTimeOffset after, DateTimeOffset until, int limit, CancellationToken cancellationToken) =>
        await dbContext.RewardLedger.AsNoTracking()
            .Where(e => e.CustomerId == customerId && e.RemainingAmount > 0 && e.ExpiresAt > after && e.ExpiresAt <= until)
            .GroupBy(e => e.ExpiresAt!.Value)
            .OrderBy(g => g.Key)
            .Take(limit)
            .Select(g => new ExpiringCreditRow(g.Sum(e => e.RemainingAmount!.Value), g.Key))
            .ToListAsync(cancellationToken);

    public async Task<(IReadOnlyList<RewardLedgerRow> Rows, int TotalCount)> GetLedgerPageAsync(
        Guid customerId, int page, int pageSize, CancellationToken cancellationToken)
    {
        // Only a reversal can be 0: it records that there was nothing left to take, which is no news for the customer.
        var entries = dbContext.RewardLedger.AsNoTracking().Where(e => e.CustomerId == customerId && e.Amount != 0);
        return await PageAsync(
            entries,
            page,
            pageSize,
            e => new RewardLedgerRow(e.Id, e.EntryType, e.State, e.Amount, e.SourceId, e.ExpiresAt, e.CreatedAt),
            cancellationToken);
    }

    public async Task<(long Available, long Pending)> GetAdminBalanceAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // One statement, so all numbers belong to the same moment. In debt no lot has anything left.
        var lots = dbContext.RewardLedger.AsNoTracking()
            .Where(e => e.CustomerId == customerId && e.RemainingAmount > 0 && (e.ExpiresAt == null || e.ExpiresAt > now));
        var row = await dbContext.RewardBalances.AsNoTracking()
            .Where(b => b.CustomerId == customerId)
            .Select(b => new { b.Available, b.Pending, Spendable = lots.Sum(e => e.RemainingAmount ?? 0) })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? (0, 0) : (Math.Min(0, row.Available) + row.Spendable, row.Pending);
    }

    public Task<(IReadOnlyList<AdminRewardLedgerRow> Rows, int TotalCount)> GetAdminLedgerPageAsync(
        Guid customerId, int page, int pageSize, CancellationToken cancellationToken) =>
        PageAsync(
            dbContext.RewardLedger.AsNoTracking().Where(e => e.CustomerId == customerId),
            page,
            pageSize,
            e => new AdminRewardLedgerRow(
                e.Id, e.EntryType, e.State, e.Amount, e.RemainingAmount, e.SourceId, e.Reason, e.CreatedByAdminId, e.ExpiresAt, e.CreatedAt),
            cancellationToken);

    private static async Task<(IReadOnlyList<TRow> Rows, int TotalCount)> PageAsync<TRow>(
        IQueryable<RewardLedgerEntry> entries, int page, int pageSize, Expression<Func<RewardLedgerEntry, TRow>> row, CancellationToken cancellationToken)
    {
        var total = await entries.CountAsync(cancellationToken);
        if (Paging.OffsetOf(page, pageSize, total) is not { } offset)
        {
            return ([], total);
        }

        var rows = await entries
            .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .Skip(offset).Take(pageSize)
            .Select(row)
            .ToListAsync(cancellationToken);
        return (rows, total);
    }
}
