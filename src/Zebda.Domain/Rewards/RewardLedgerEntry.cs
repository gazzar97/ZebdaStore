using Zebda.Domain.Common;

namespace Zebda.Domain.Rewards;

/// <summary>
/// One row of the append-only credit ledger (<c>rewards.reward_ledger</c>, docs/05 §3.7). Only
/// <see cref="RemainingAmount"/> changes after insert, and state, <see cref="AvailableAt"/> and <see cref="ExpiresAt"/>
/// once, when pending credit is granted. A <b>lot</b> is a positive <c>Available</c> row with a
/// <see cref="RemainingAmount"/>. Created and changed only by <see cref="RewardAccount"/>.
/// </summary>
public sealed class RewardLedgerEntry : Entity
{
    private RewardLedgerEntry()
    {
    }

    public Guid CustomerId { get; private set; }

    public RewardEntryType EntryType { get; private set; }

    /// <summary>Signed piastres: + credit, − debit.</summary>
    public long Amount { get; private set; }

    public RewardEntryState State { get; private set; }

    public DateTimeOffset? AvailableAt { get; private set; }

    /// <summary>Lots only; <c>null</c> while pending.</summary>
    public DateTimeOffset? ExpiresAt { get; private set; }

    /// <summary>Unspent part of a lot; <c>null</c> for every other row.</summary>
    public long? RemainingAmount { get; private set; }

    public RewardSourceType SourceType { get; private set; }

    public Guid SourceId { get; private set; }

    /// <summary>
    /// <see cref="RewardEntryType.SpendReversed"/> only: the <c>Earned</c> or <c>Adjustment</c> row the credit first came
    /// from. It stays the same however often the credit is spent and restored.
    /// </summary>
    public Guid? OriginEntryId { get; private set; }

    /// <summary>Mandatory for <see cref="RewardEntryType.Adjustment"/>.</summary>
    public string? Reason { get; private set; }

    public Guid? CreatedByAdminId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>A lot at or past its expiry is never spendable, even before its <c>Expired</c> row is written.</summary>
    public bool IsExpired(DateTimeOffset now) => ExpiresAt <= now;

    internal static RewardLedgerEntry PendingEarned(Guid customerId, Guid campaignRewardId, long amount, DateTimeOffset now) =>
        Create(customerId, RewardEntryType.Earned, amount, RewardEntryState.Pending, RewardSourceType.CampaignReward, campaignRewardId, now);

    /// <summary>A lot with credit an order gives back; <paramref name="remaining"/> is lower than the amount when it repaid debt.</summary>
    internal static RewardLedgerEntry RestoredLot(
        Guid customerId, Guid orderId, Guid originEntryId, long amount, long remaining, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        var entry = Create(customerId, RewardEntryType.SpendReversed, amount, RewardEntryState.Available, RewardSourceType.Order, orderId, now);
        entry.OriginEntryId = originEntryId;
        entry.ExpiresAt = expiresAt;
        entry.RemainingAmount = remaining;
        return entry;
    }

    /// <summary>A lot with credit an admin adds; <paramref name="remaining"/> is lower than the amount when it repaid debt.</summary>
    internal static RewardLedgerEntry AdjustmentLot(
        Guid customerId, Guid adjustmentId, long amount, long remaining, string reason, Guid adminId, DateTimeOffset expiresAt, DateTimeOffset now)
    {
        var entry = Create(customerId, RewardEntryType.Adjustment, amount, RewardEntryState.Available, RewardSourceType.Admin, adjustmentId, now);
        entry.ExpiresAt = expiresAt;
        entry.RemainingAmount = remaining;
        entry.Reason = reason;
        entry.CreatedByAdminId = adminId;
        return entry;
    }

    /// <summary>A row of −<paramref name="amount"/> for credit an admin takes away.</summary>
    internal static RewardLedgerEntry Deduction(Guid customerId, Guid adjustmentId, long amount, string reason, Guid adminId, DateTimeOffset now)
    {
        var entry = Debit(customerId, RewardEntryType.Adjustment, amount, RewardEntryState.Available, RewardSourceType.Admin, adjustmentId, now);
        entry.Reason = reason;
        entry.CreatedByAdminId = adminId;
        return entry;
    }

    /// <summary>A row of −<paramref name="amount"/>. Only a reversal may be 0: it records that there was nothing left to take.</summary>
    internal static RewardLedgerEntry Debit(
        Guid customerId,
        RewardEntryType entryType,
        long amount,
        RewardEntryState state,
        RewardSourceType sourceType,
        Guid sourceId,
        DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        if (entryType != RewardEntryType.Reversed)
        {
            ArgumentOutOfRangeException.ThrowIfZero(amount);
        }

        return Create(customerId, entryType, -amount, state, sourceType, sourceId, now);
    }

    internal void Grant(DateTimeOffset now, DateTimeOffset expiresAt, long remaining)
    {
        State = RewardEntryState.Available;
        AvailableAt = now;
        ExpiresAt = expiresAt;
        RemainingAmount = remaining;
    }

    /// <summary>Uses up to <paramref name="wanted"/> of the lot and returns the amount taken.</summary>
    internal long Take(long wanted)
    {
        var taken = Math.Min(wanted, RemainingAmount ?? 0);
        RemainingAmount -= taken;
        return taken;
    }

    private static RewardLedgerEntry Create(
        Guid customerId,
        RewardEntryType entryType,
        long amount,
        RewardEntryState state,
        RewardSourceType sourceType,
        Guid sourceId,
        DateTimeOffset now) =>
        new()
        {
            CustomerId = customerId,
            EntryType = entryType,
            Amount = amount,
            State = state,
            AvailableAt = state == RewardEntryState.Available ? now : null,
            SourceType = sourceType,
            SourceId = sourceId,
            CreatedAt = now,
        };
}
