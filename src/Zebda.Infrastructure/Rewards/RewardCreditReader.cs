using Microsoft.EntityFrameworkCore;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Rewards;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Rewards;

/// <summary>
/// <see cref="IRewardCreditReader"/>. Available credit comes from the lots, because <c>reward_balances.available</c> still
/// contains credit that expired since the last write. Only untracked projections: after a failed checkout the quote runs in
/// the same <see cref="ZebdaDbContext"/>, which still tracks rolled-back values.
/// </summary>
internal sealed class RewardCreditReader(ZebdaDbContext dbContext, TimeProvider timeProvider) : IRewardCreditReader
{
    public Task<long> GetAvailableAsync(Guid customerId, CancellationToken cancellationToken) =>
        SpendableLots(customerId, timeProvider.GetUtcNow()).SumAsync(e => e.RemainingAmount ?? 0, cancellationToken);

    public async Task<RewardBalance> GetBalanceAsync(Guid customerId, CancellationToken cancellationToken)
    {
        // One statement, so both numbers belong to the same moment. Every lot has a balance row.
        var lots = SpendableLots(customerId, timeProvider.GetUtcNow());
        return await dbContext.RewardBalances.AsNoTracking()
            .Where(b => b.CustomerId == customerId)
            .Select(b => new RewardBalance(lots.Sum(e => e.RemainingAmount ?? 0), b.Pending))
            .FirstOrDefaultAsync(cancellationToken) ?? new RewardBalance(0, 0);
    }

    private IQueryable<RewardLedgerEntry> SpendableLots(Guid customerId, DateTimeOffset now) =>
        dbContext.RewardLedger.AsNoTracking()
            .Where(e => e.CustomerId == customerId && e.RemainingAmount > 0 && (e.ExpiresAt == null || e.ExpiresAt > now));
}
