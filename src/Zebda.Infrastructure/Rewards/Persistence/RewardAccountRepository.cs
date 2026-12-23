using Microsoft.EntityFrameworkCore;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Domain.Rewards;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Rewards.Persistence;

internal sealed class RewardAccountRepository(ZebdaDbContext dbContext) : IRewardAccountRepository
{
    public void BeginOperation()
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The reward ledger is written inside the caller's transaction.");
        }

        // EF keeps the values of rows it already tracks, so rows from an earlier operation would hide newer commits.
        // Rows are detached before the rows they reference: allocations, then restored lots, then their origins.
        var tracked = dbContext.ChangeTracker.Entries()
            .Where(e => e.Entity is RewardSpendAllocation or RewardLedgerEntry or RewardAccount)
            .OrderBy(e => e.Entity switch
            {
                RewardSpendAllocation => 0,
                RewardLedgerEntry { OriginEntryId: not null } => 1,
                _ => 2,
            })
            .ToList();
        foreach (var entry in tracked)
        {
            entry.State = EntityState.Detached;
        }
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> FindRewardOwnersAsync(IReadOnlyCollection<Guid> campaignRewardIds, CancellationToken cancellationToken)
    {
        if (campaignRewardIds.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        return await dbContext.RewardLedger.AsNoTracking()
            .Where(e => e.SourceType == RewardSourceType.CampaignReward && campaignRewardIds.Contains(e.SourceId) && e.EntryType == RewardEntryType.Earned)
            .ToDictionaryAsync(e => e.SourceId, e => e.CustomerId, cancellationToken);
    }

    public async Task<RewardAccount> LockAsync(
        Guid customerId, IReadOnlyCollection<Guid> campaignRewardIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var account = await CreateAndLockRowAsync(customerId, now, cancellationToken);
        var openLots = await LoadOpenLotsAsync(customerId, cancellationToken);
        var entries = await LoadSourceEntriesAsync(RewardSourceType.CampaignReward, campaignRewardIds, cancellationToken);
        var grantedIds = entries.Where(e => e.EntryType == RewardEntryType.Earned && e.State == RewardEntryState.Available).Select(e => e.Id).ToList();
        if (grantedIds.Count == 0)
        {
            account.Load(openLots, entries);
            return account;
        }

        // What already expired or was deducted of these rewards, also after a restore, which a reversal must not take back again.
        var restoredLots = await dbContext.RewardLedger
            .Where(e => e.CustomerId == customerId && e.OriginEntryId != null && grantedIds.Contains(e.OriginEntryId.Value))
            .ToListAsync(cancellationToken);
        List<Guid> lotIds = [.. grantedIds, .. restoredLots.Select(e => e.Id)];
        var expired = await dbContext.RewardLedger
            .Where(e => e.CustomerId == customerId && e.EntryType == RewardEntryType.Expired
                && e.SourceType == RewardSourceType.LedgerEntry && lotIds.Contains(e.SourceId))
            .ToListAsync(cancellationToken);
        var deductions = await dbContext.RewardSpendAllocations.AsNoTracking()
            .Where(a => lotIds.Contains(a.LotEntryId)
                && dbContext.RewardLedger.Any(e => e.Id == a.SpendEntryId && e.EntryType == RewardEntryType.Adjustment))
            .ToListAsync(cancellationToken);
        var creditInOrders = -await dbContext.RewardLedger
            .Where(e => e.CustomerId == customerId && (e.EntryType == RewardEntryType.Spent || e.EntryType == RewardEntryType.SpendReversed))
            .SumAsync(e => e.Amount, cancellationToken);

        account.Load(openLots, [.. entries, .. restoredLots, .. expired], creditInOrders: creditInOrders, deductions: deductions);
        return account;
    }

    public async Task<RewardAccount?> LockForSpendAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken)
    {
        var account = await LockRowAsync(customerId, cancellationToken);
        account?.Load(
            await LoadOpenLotsAsync(customerId, cancellationToken),
            await LoadSourceEntriesAsync(RewardSourceType.Order, [orderId], cancellationToken));
        return account;
    }

    public async Task<RewardAccount?> LockForRestoreAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken)
    {
        var account = await LockRowAsync(customerId, cancellationToken);
        if (account is null)
        {
            return null;
        }

        var openLots = await LoadOpenLotsAsync(customerId, cancellationToken);
        var spent = await LoadSourceEntriesAsync(RewardSourceType.Order, [orderId], cancellationToken);
        var restored = await dbContext.RewardLedger
            .Where(e => e.SourceType == RewardSourceType.Order && e.SourceId == orderId && e.EntryType == RewardEntryType.SpendReversed)
            .ToListAsync(cancellationToken);

        var spendIds = spent.Select(e => e.Id).ToList();
        var allocations = await dbContext.RewardSpendAllocations.Where(a => spendIds.Contains(a.SpendEntryId)).ToListAsync(cancellationToken);

        // Usually empty by now, so not among the open lots.
        var lotIds = allocations.Select(a => a.LotEntryId).ToList();
        var paidFrom = await dbContext.RewardLedger.Where(e => lotIds.Contains(e.Id)).ToListAsync(cancellationToken);

        account.Load(openLots, [.. spent, .. restored, .. paidFrom], allocations);
        return account;
    }

    public async Task<RewardAccount> LockForAdjustmentAsync(
        Guid customerId, Guid adjustmentId, bool createIfMissing, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var account = createIfMissing
            ? await CreateAndLockRowAsync(customerId, now, cancellationToken)
            : await LockRowAsync(customerId, cancellationToken) ?? RewardAccount.Open(customerId, now);
        account.Load(
            await LoadOpenLotsAsync(customerId, cancellationToken),
            await LoadSourceEntriesAsync(RewardSourceType.Admin, [adjustmentId], cancellationToken));
        return account;
    }

    public async Task<RewardAccount?> LockForExpiryAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var account = await LockRowAsync(customerId, cancellationToken);
        account?.Load(await LoadOpenLotsAsync(customerId, cancellationToken), []);
        return account;
    }

    public void AddNewRows(RewardAccount account)
    {
        dbContext.RewardLedger.AddRange(account.NewEntries);
        dbContext.RewardSpendAllocations.AddRange(account.NewAllocations);
    }

    private async Task<RewardAccount> CreateAndLockRowAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO rewards.reward_balances (customer_id, available, pending, updated_at) VALUES ({customerId}, 0, 0, {now})
            ON CONFLICT (customer_id) DO NOTHING
            """,
            cancellationToken);
        return await LockRowAsync(customerId, cancellationToken)
            ?? throw new InvalidOperationException($"The reward balance of customer {customerId} disappeared.");
    }

    private async Task<RewardAccount?> LockRowAsync(Guid customerId, CancellationToken cancellationToken)
    {
        // Lock first, read afterwards: under READ COMMITTED each later statement sees what the previous lock holder committed.
        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM rewards.reward_balances WHERE customer_id = {customerId} FOR UPDATE", cancellationToken);
        return await dbContext.RewardBalances.FirstOrDefaultAsync(a => a.CustomerId == customerId, cancellationToken);
    }

    private Task<List<RewardLedgerEntry>> LoadOpenLotsAsync(Guid customerId, CancellationToken cancellationToken) =>
        dbContext.RewardLedger.Where(e => e.CustomerId == customerId && e.RemainingAmount > 0).ToListAsync(cancellationToken);

    /// <summary>The entry types are those of <c>ux_reward_ledger_source</c>, so the partial index serves the lookup.</summary>
    private Task<List<RewardLedgerEntry>> LoadSourceEntriesAsync(
        RewardSourceType sourceType, IReadOnlyCollection<Guid> sourceIds, CancellationToken cancellationToken) =>
        dbContext.RewardLedger
            .Where(e => e.SourceType == sourceType && sourceIds.Contains(e.SourceId)
                && (e.EntryType == RewardEntryType.Earned || e.EntryType == RewardEntryType.Spent || e.EntryType == RewardEntryType.Reversed
                    || e.EntryType == RewardEntryType.Adjustment))
            .ToListAsync(cancellationToken);
}
