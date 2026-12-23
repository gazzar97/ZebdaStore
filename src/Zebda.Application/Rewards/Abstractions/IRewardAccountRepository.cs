using Zebda.Domain.Rewards;

namespace Zebda.Application.Rewards.Abstractions;

/// <summary>Constraint names a handler maps to a business error.</summary>
public static class RewardConstraints
{
    /// <summary><c>UNIQUE (source_type, source_id, entry_type)</c>: for an adjustment, one row per <c>Idempotency-Key</c>.</summary>
    public const string LedgerSource = "ux_reward_ledger_source";
}

/// <summary>Loads and stores reward accounts under the lock of their <c>reward_balances</c> row.</summary>
public interface IRewardAccountRepository
{
    /// <summary>
    /// Starts one ledger operation: throws <see cref="InvalidOperationException"/> outside a transaction and forgets reward
    /// rows tracked earlier, so the operation reads what is in the database once it holds the lock.
    /// </summary>
    void BeginOperation();

    /// <summary>The customer of each campaign reward that has an <c>Earned</c> row; unknown ids are absent. Takes no lock.</summary>
    Task<IReadOnlyDictionary<Guid, Guid>> FindRewardOwnersAsync(IReadOnlyCollection<Guid> campaignRewardIds, CancellationToken cancellationToken);

    /// <summary>
    /// Creates the balance row if missing, locks it and loads the open lots and the rows of these campaign rewards. For rewards
    /// already granted it adds what a reversal needs: the lots restored from them, the <c>Expired</c> rows of all these lots,
    /// what admins deducted from them and the customer's credit in orders.
    /// </summary>
    Task<RewardAccount> LockAsync(Guid customerId, IReadOnlyCollection<Guid> campaignRewardIds, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Locks the account with the rows of this order; <c>null</c> (nothing created) when the customer never had credit.</summary>
    Task<RewardAccount?> LockForSpendAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Locks the account with the <c>Spent</c> and <c>SpendReversed</c> rows of this order, the allocations of its spend and
    /// the lots they name; <c>null</c> (nothing created) when the customer never had credit.
    /// </summary>
    Task<RewardAccount?> LockForRestoreAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken);

    /// <summary>
    /// Locks the account with the open lots and the row of this adjustment, whichever customer it belongs to. Without a balance
    /// row it is created only with <paramref name="createIfMissing"/>; otherwise the result is an empty account that is not
    /// stored.
    /// </summary>
    Task<RewardAccount> LockForAdjustmentAsync(
        Guid customerId, Guid adjustmentId, bool createIfMissing, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Locks the account with its open lots; <c>null</c> without a balance row.</summary>
    Task<RewardAccount?> LockForExpiryAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>Adds the account's new rows; changes to loaded rows are saved with them.</summary>
    void AddNewRows(RewardAccount account);
}
