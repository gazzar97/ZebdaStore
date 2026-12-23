namespace Zebda.Domain.Rewards;

/// <summary>
/// Which lot paid how much of a <see cref="RewardEntryType.Spent"/> row or of a negative
/// <see cref="RewardEntryType.Adjustment"/> (<c>rewards.reward_spend_allocations</c>).
/// </summary>
public sealed class RewardSpendAllocation
{
    private RewardSpendAllocation()
    {
    }

    /// <summary>The row that took the credit.</summary>
    public Guid SpendEntryId { get; private set; }

    public Guid LotEntryId { get; private set; }

    public long Amount { get; private set; }

    internal static RewardSpendAllocation Create(Guid spendEntryId, Guid lotEntryId, long amount) =>
        new() { SpendEntryId = spendEntryId, LotEntryId = lotEntryId, Amount = amount };
}
