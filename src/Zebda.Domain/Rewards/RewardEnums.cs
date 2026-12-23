namespace Zebda.Domain.Rewards;

/// <summary>Kind of a ledger row (<c>reward_ledger.entry_type</c>). The sign of the amount follows from it.</summary>
public enum RewardEntryType
{
    /// <summary>Credit from a campaign reward (+).</summary>
    Earned,

    /// <summary>Credit used to pay an order (−).</summary>
    Spent,

    /// <summary>Spent credit given back as a new lot (+, D-064).</summary>
    SpendReversed,

    /// <summary>A pending reward voided, or a granted reward taken back (−).</summary>
    Reversed,

    /// <summary>The unspent part of a lot that passed its expiry (−).</summary>
    Expired,

    /// <summary>Manual change by an admin (any sign, reason required): an addition is a lot (D-065), a deduction is not.</summary>
    Adjustment,
}

/// <summary>Whether a ledger row counts toward the pending or the available balance (<c>reward_ledger.state</c>).</summary>
public enum RewardEntryState
{
    Pending,
    Available,
}

/// <summary>What <c>reward_ledger.source_id</c> refers to.</summary>
public enum RewardSourceType
{
    CampaignReward,
    Order,

    /// <summary><see cref="RewardEntryType.Adjustment"/> rows; the id is the <c>Idempotency-Key</c> of the request.</summary>
    Admin,

    /// <summary><see cref="RewardEntryType.Expired"/> rows point to their lot.</summary>
    LedgerEntry,
}
