using Zebda.Domain.Common;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Domain.Gamification.Evaluation;

/// <summary>
/// The organiser's reward when it is credit (08 §5). It does not change the order, so neither the global cap nor <c>stackable</c>
/// limits it (D-070).
/// </summary>
public static class OrganiserCredit
{
    /// <summary>Piastres, at most <see cref="OrganiserReward.MaxAmount"/>; a fixed amount is not limited by the basis.</summary>
    /// <exception cref="ArgumentException">An <see cref="OrganiserRewardKind.Instant"/> reward: that is a discount of the quote.</exception>
    public static long Amount(OrganiserReward reward, RewardTier tier, RewardBasisAmounts amounts)
    {
        ArgumentNullException.ThrowIfNull(reward);
        ArgumentNullException.ThrowIfNull(tier);
        ArgumentNullException.ThrowIfNull(amounts);
        if (reward.Kind != OrganiserRewardKind.Credit)
        {
            throw new ArgumentException("Only a credit reward has a credit amount.", nameof(reward));
        }

        var basis = reward.Basis == RewardBasis.GroupSubtotal ? amounts.GroupSubtotal : amounts.OrganiserItemsSubtotal;
        return Math.Min(reward.ValueType == RewardValueType.Fixed ? tier.Value : BasisPoints.HalfUp(basis, (int)tier.Value), reward.MaxAmount);
    }
}

/// <summary>What is left after promotions, promo code and the global cap; delivery and used credit are not in it.</summary>
public sealed record RewardBasisAmounts(long GroupSubtotal, long OrganiserItemsSubtotal);
