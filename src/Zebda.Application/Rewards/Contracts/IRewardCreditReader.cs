namespace Zebda.Application.Rewards.Contracts;

/// <summary>The customer's reward credit for display and pricing (piastres). Only <see cref="IRewardLedger"/> changes it.</summary>
public interface IRewardCreditReader
{
    /// <summary>
    /// What <see cref="IRewardLedger.TrySpendAsync"/> accepts now: unspent credit that has not expired, even when its expiry is
    /// not recorded yet. 0 for a customer in debt or without credit.
    /// </summary>
    Task<long> GetAvailableAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary><see cref="GetAvailableAsync"/> together with the credit that waits for a delivery.</summary>
    Task<RewardBalance> GetBalanceAsync(Guid customerId, CancellationToken cancellationToken);
}

/// <summary>Piastres; neither is ever negative.</summary>
public sealed record RewardBalance(long Available, long Pending);
