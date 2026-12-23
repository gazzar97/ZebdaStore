namespace Zebda.Application.Rewards.Contracts;

/// <summary>
/// Writes the customer's reward credit (amounts in piastres). Every method runs in the caller's transaction and throws
/// <see cref="InvalidOperationException"/> without one; it never begins or commits. It saves its rows at once, which also
/// saves the caller's other tracked changes. Accounts are locked in ascending customer id, whatever the input order.
/// Repeating a call for the same source changes nothing.
/// </summary>
public interface IRewardLedger
{
    /// <summary>Records credit that is expected but not spendable yet.</summary>
    Task AddPendingAsync(IReadOnlyCollection<PendingCredit> credits, CancellationToken cancellationToken);

    /// <summary>Makes pending credit spendable, after repaying debt. Voided credit stays void. Throws for an unknown reward.</summary>
    Task GrantAsync(IReadOnlyCollection<CreditGrant> grants, CancellationToken cancellationToken);

    /// <summary>Cancels credit that is still pending; granted credit is not touched. Throws for an unknown reward.</summary>
    Task VoidPendingAsync(IReadOnlyCollection<Guid> campaignRewardIds, CancellationToken cancellationToken);

    /// <summary>
    /// Takes back the part of granted credit that has not expired, but never more than the customer still holds or has in
    /// orders; voids it when it is still pending. The balance becomes negative only for credit that was already spent. A
    /// reversal with nothing left to take back is recorded with amount 0, so repeating it later takes nothing either. Throws
    /// for an unknown reward.
    /// </summary>
    Task ReverseGrantedAsync(IReadOnlyCollection<Guid> campaignRewardIds, CancellationToken cancellationToken);

    /// <summary>
    /// Pays part of an order with credit. <c>false</c> (nothing written) when the spendable credit is smaller than
    /// <paramref name="amount"/>. <c>true</c> without a second spend when the order already spent this amount; throws when it
    /// spent another amount.
    /// </summary>
    Task<bool> TrySpendAsync(Guid customerId, Guid orderId, long amount, CancellationToken cancellationToken);

    /// <summary>
    /// Gives back the credit an order spent, usable for at least 7 days (D-064), after repaying debt. Does nothing when the
    /// order spent no credit or was already restored. Throws when the spend belongs to another customer.
    /// </summary>
    Task RestoreSpendAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken);
}

/// <summary>Expected credit of one campaign reward.</summary>
public sealed record PendingCredit(Guid CampaignRewardId, Guid CustomerId, long Amount);

/// <summary>A pending reward to make available; it expires <paramref name="ExpiresInDays"/> days (≥ 1) after the grant.</summary>
public sealed record CreditGrant(Guid CampaignRewardId, int ExpiresInDays);
