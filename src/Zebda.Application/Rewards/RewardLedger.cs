using Zebda.Application.Abstractions;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Rewards;

namespace Zebda.Application.Rewards;

/// <summary><see cref="IRewardLedger"/>: locks the accounts, applies the rules of <see cref="RewardAccount"/> and saves.</summary>
internal sealed class RewardLedger(IRewardAccountRepository accounts, IUnitOfWork unitOfWork, TimeProvider timeProvider) : IRewardLedger
{
    public async Task AddPendingAsync(IReadOnlyCollection<PendingCredit> credits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(credits);
        accounts.BeginOperation();
        foreach (var credit in credits)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(credit.Amount, nameof(credits));
        }

        await ApplyAsync(
            credits,
            c => c.CustomerId,
            c => c.CampaignRewardId,
            (account, c, now) => account.AddPending(c.CampaignRewardId, c.Amount, now),
            cancellationToken);
    }

    public async Task GrantAsync(IReadOnlyCollection<CreditGrant> grants, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(grants);
        accounts.BeginOperation();
        foreach (var grant in grants)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(grant.ExpiresInDays, nameof(grants));
        }

        await ApplyToKnownAsync(
            grants, g => g.CampaignRewardId, (account, g, now) => account.Grant(g.CampaignRewardId, g.ExpiresInDays, now), cancellationToken);
    }

    public async Task VoidPendingAsync(IReadOnlyCollection<Guid> campaignRewardIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(campaignRewardIds);
        accounts.BeginOperation();
        await ApplyToKnownAsync(campaignRewardIds, id => id, (account, id, now) => account.VoidPending(id, now), cancellationToken);
    }

    public async Task ReverseGrantedAsync(IReadOnlyCollection<Guid> campaignRewardIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(campaignRewardIds);
        accounts.BeginOperation();
        await ApplyToKnownAsync(campaignRewardIds, id => id, (account, id, now) => account.Reverse(id, now), cancellationToken);
    }

    public async Task<bool> TrySpendAsync(Guid customerId, Guid orderId, long amount, CancellationToken cancellationToken)
    {
        accounts.BeginOperation();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        var now = timeProvider.GetUtcNow();
        var account = await accounts.LockForSpendAsync(customerId, orderId, cancellationToken);
        if (account is null || !account.TrySpend(orderId, amount, now))
        {
            return false;
        }

        accounts.AddNewRows(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task RestoreSpendAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken)
    {
        accounts.BeginOperation();

        var now = timeProvider.GetUtcNow();
        var account = await accounts.LockForRestoreAsync(customerId, orderId, cancellationToken);
        if (account is null)
        {
            return;
        }

        account.RestoreSpend(orderId, now);
        accounts.AddNewRows(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>For rewards that must already be in the ledger: an unknown id is a caller bug and fails before any write.</summary>
    private async Task ApplyToKnownAsync<T>(
        IReadOnlyCollection<T> items,
        Func<T, Guid> campaignRewardId,
        Action<RewardAccount, T, DateTimeOffset> apply,
        CancellationToken cancellationToken)
    {
        var ids = items.Select(campaignRewardId).Distinct().ToList();
        var owners = await accounts.FindRewardOwnersAsync(ids, cancellationToken);
        var unknown = ids.Where(id => !owners.ContainsKey(id)).ToList();
        if (unknown.Count > 0)
        {
            throw new InvalidOperationException($"No reward ledger entry for campaign reward(s) {string.Join(", ", unknown)}.");
        }

        await ApplyAsync(items, item => owners[campaignRewardId(item)], campaignRewardId, apply, cancellationToken);
    }

    private async Task ApplyAsync<T>(
        IReadOnlyCollection<T> items,
        Func<T, Guid> customerId,
        Func<T, Guid> campaignRewardId,
        Action<RewardAccount, T, DateTimeOffset> apply,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        // Ascending customer id: the lock order of docs/05 §4 rule 9.
        foreach (var group in items.GroupBy(customerId).OrderBy(g => g.Key))
        {
            var account = await accounts.LockAsync(group.Key, group.Select(campaignRewardId).Distinct().ToList(), now, cancellationToken);
            foreach (var item in group)
            {
                apply(account, item, now);
            }

            accounts.AddNewRows(account);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
