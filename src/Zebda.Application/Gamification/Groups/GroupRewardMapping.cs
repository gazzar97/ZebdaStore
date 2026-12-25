using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;
using Zebda.Domain.Gamification.Groups;

namespace Zebda.Application.Gamification.Groups;

/// <summary>Between the decision about the group (Gamification) and the price of its order (Pricing). Pure, so the simulator uses it too.</summary>
internal static class GroupRewardMapping
{
    /// <summary>The name of the discount in the quote and on the order.</summary>
    public const string Label = "مكافأة الطلب الجماعي";

    /// <summary>The discount of an instant reward; <c>null</c> when there is none or when the reward is credit.</summary>
    /// <param name="organiserPositions">Positions of the organiser's lines in the quote.</param>
    public static QuoteGroupReward? ToQuoteReward(Guid campaignId, CampaignRules rules, RewardTier? tier, IReadOnlyCollection<int> organiserPositions)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(organiserPositions);

        var reward = rules.OrganiserReward;
        return tier is null || reward.Kind != OrganiserRewardKind.Instant
            ? null
            : new QuoteGroupReward(
                campaignId,
                Label,
                reward.ValueType == RewardValueType.Percent ? GroupRewardValueType.Percent : GroupRewardValueType.Fixed,
                tier.Value,
                reward.MaxAmount,
                rules.Stackable,

                // An empty list stays empty: null means every line, so the friends' items would be discounted.
                reward.Basis == RewardBasis.GroupSubtotal ? null : organiserPositions);
    }

    /// <summary>The kind the organiser's reward is shown and stored with.</summary>
    public static RewardKind KindOf(OrganiserReward reward)
    {
        ArgumentNullException.ThrowIfNull(reward);

        return reward.Kind == OrganiserRewardKind.Credit ? RewardKind.Credit
            : reward.ValueType == RewardValueType.Percent ? RewardKind.InstantPercent
            : RewardKind.InstantFixed;
    }

    /// <summary>What the organiser gets, as a discount or as credit, in piastres; 0 = nothing.</summary>
    /// <param name="priced">The finished quote, with the reward of <see cref="ToQuoteReward"/>.</param>
    /// <param name="organiserPositions">As for <see cref="ToQuoteReward"/>.</param>
    public static long OrganiserAmount(CampaignRules rules, RewardTier? tier, PricedQuote priced, IReadOnlyCollection<int> organiserPositions)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(priced);
        ArgumentNullException.ThrowIfNull(organiserPositions);

        if (tier is null)
        {
            return 0;
        }

        var quote = priced.Quote;
        if (rules.OrganiserReward.Kind == OrganiserRewardKind.Instant)
        {
            return quote.Discounts.Where(d => d.Source == DiscountSource.GroupReward).Sum(d => d.Amount);
        }

        var organiserItems = organiserPositions
            .Where(p => quote.Lines[p].Issue is null)
            .Sum(p => quote.Lines[p].LineSubtotal - priced.LineDiscounts.GetValueOrDefault(p));
        return OrganiserCredit.Amount(rules.OrganiserReward, tier, new RewardBasisAmounts(quote.Subtotal - quote.DiscountTotal, organiserItems));
    }
}
