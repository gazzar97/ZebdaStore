using Zebda.Domain.Common;

namespace Zebda.Domain.Gamification.Groups;

/// <summary>One reward of one person for one order (<c>gamification.campaign_rewards</c>, 08 §6), in piastres.</summary>
public sealed class CampaignReward : Entity
{
    private CampaignReward()
    {
    }

    public Guid CampaignId { get; private set; }

    public Guid? GroupOrderId { get; private set; }

    public Guid OrderId { get; private set; }

    public Guid BeneficiaryCustomerId { get; private set; }

    public BeneficiaryRole BeneficiaryRole { get; private set; }

    public RewardKind RewardKind { get; private set; }

    public long Amount { get; private set; }

    public CampaignRewardStatus Status { get; private set; }

    /// <summary><c>qualifyingMembers</c> of the tier used; 0 for a friend's reward without a tier.</summary>
    public int TierReached { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Credit waits for the delivery; an instant reward is already a discount on the order.</summary>
    /// <param name="amount">More than 0: a reward of 0 is not written.</param>
    public static CampaignReward Create(
        Guid campaignId, Guid groupOrderId, Guid orderId, Guid beneficiaryCustomerId, BeneficiaryRole role, RewardKind kind, long amount, int tierReached, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentOutOfRangeException.ThrowIfNegative(tierReached);

        return new CampaignReward
        {
            CampaignId = campaignId,
            GroupOrderId = groupOrderId,
            OrderId = orderId,
            BeneficiaryCustomerId = beneficiaryCustomerId,
            BeneficiaryRole = role,
            RewardKind = kind,
            Amount = amount,
            Status = kind == RewardKind.Credit ? CampaignRewardStatus.Pending : CampaignRewardStatus.Applied,
            TierReached = tierReached,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }
}
