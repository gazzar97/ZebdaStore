using Zebda.Application.Gamification.Groups;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Application.Tests.Gamification;

/// <summary>P5 B3b, «lines and quote» 4 and 5: from the decision about the group to the quote, and back to the organiser's reward.</summary>
public sealed class GroupRewardMappingTests
{
    private static readonly Guid CampaignId = Guid.CreateVersion7();
    private static readonly RewardTier Tier = new() { QualifyingMembers = 1, Value = 500 };

    private static CampaignRules Rules(OrganiserRewardKind kind, RewardValueType type, RewardBasis basis, bool stackable = true, long maxAmount = 15_000)
    {
        var rules = GroupTestWorld.Rules();
        return rules with { Stackable = stackable, OrganiserReward = rules.OrganiserReward with { Kind = kind, ValueType = type, Basis = basis, MaxAmount = maxAmount, Tiers = [Tier] } };
    }

    [Theory]
    [InlineData(RewardValueType.Percent, GroupRewardValueType.Percent, true)]
    [InlineData(RewardValueType.Fixed, GroupRewardValueType.Fixed, false)]
    public void AnInstantReward_IsADiscountWithTheValuesOfTheRules(RewardValueType type, GroupRewardValueType expected, bool stackable)
    {
        var rules = Rules(OrganiserRewardKind.Instant, type, RewardBasis.GroupSubtotal, stackable, maxAmount: 7_777);

        GroupRewardMapping.ToQuoteReward(CampaignId, rules, Tier with { Value = 321 }, [0, 1])
            .ShouldBe(new QuoteGroupReward(CampaignId, "مكافأة الطلب الجماعي", expected, 321, 7_777, stackable, OnlyPositions: null));
    }

    /// <summary>For a fixed amount too; an empty list must not become <c>null</c>, which means every line.</summary>
    [Theory]
    [InlineData(RewardValueType.Percent)]
    [InlineData(RewardValueType.Fixed)]
    public void OnlyTheBasis_DecidesAboutThePositions(RewardValueType type)
    {
        var group = Rules(OrganiserRewardKind.Instant, type, RewardBasis.GroupSubtotal);
        var organiser = Rules(OrganiserRewardKind.Instant, type, RewardBasis.OrganiserItemsSubtotal);

        GroupRewardMapping.ToQuoteReward(CampaignId, group, Tier, [0, 2])!.OnlyPositions.ShouldBeNull();
        GroupRewardMapping.ToQuoteReward(CampaignId, group, Tier, [])!.OnlyPositions.ShouldBeNull();
        GroupRewardMapping.ToQuoteReward(CampaignId, organiser, Tier, [0, 2])!.OnlyPositions.ShouldBe([0, 2]);
        GroupRewardMapping.ToQuoteReward(CampaignId, organiser, Tier, [])!.OnlyPositions.ShouldNotBeNull().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(RewardBasis.GroupSubtotal)]
    [InlineData(RewardBasis.OrganiserItemsSubtotal)]
    public void NoTier_OrCredit_IsNoDiscount(RewardBasis basis)
    {
        GroupRewardMapping.ToQuoteReward(CampaignId, Rules(OrganiserRewardKind.Instant, RewardValueType.Percent, basis), null, [0]).ShouldBeNull();
        GroupRewardMapping.ToQuoteReward(CampaignId, Rules(OrganiserRewardKind.Credit, RewardValueType.Percent, basis), Tier, [0]).ShouldBeNull();
    }

    /// <summary>
    /// Lines 0 and 2 are the organiser's, 2 with an issue. 60,000 without it, 5,000 promotion (3,000 on line 0) and 1,000 reward (400 on
    /// line 0), so 54,000 are left on the group and 16,600 on the organiser's items.
    /// </summary>
    private static PricedQuote Priced(params QuoteDiscount[] discounts)
    {
        QuoteLine Line(long subtotal, bool hasIssue) => new(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "منتج", "عبوة", null, 1, subtotal, null, subtotal, LineAvailability.Available, null, hasIssue ? new("cart.max_per_order_exceeded", "كثير") : null);

        var quote = new Quote([Line(20_000, false), Line(40_000, false), Line(9_000, true)], 60_000, discounts, 6_000, 0, 0, 0, 0, 0, 54_000, 0, true, false, null);
        return new PricedQuote(quote, new Dictionary<int, long> { [0] = 3_400, [1] = 2_600 }, null, 0);
    }

    [Fact]
    public void AnInstantAmount_IsWhatTheQuoteGave()
    {
        var rules = Rules(OrganiserRewardKind.Instant, RewardValueType.Fixed, RewardBasis.GroupSubtotal);
        var promotion = new QuoteDiscount(DiscountSource.Promotion, Guid.CreateVersion7(), "عرض", 5_000);

        GroupRewardMapping.OrganiserAmount(rules, Tier, Priced(promotion, new(DiscountSource.GroupReward, CampaignId, "مكافأة", 1_000)), [0, 2]).ShouldBe(1_000);
        GroupRewardMapping.OrganiserAmount(rules, Tier, Priced(promotion), [0, 2]).ShouldBe(0);
    }

    [Theory]
    [InlineData(RewardValueType.Percent, RewardBasis.GroupSubtotal, 15_000, 2_700)]
    [InlineData(RewardValueType.Percent, RewardBasis.OrganiserItemsSubtotal, 15_000, 830)]
    [InlineData(RewardValueType.Percent, RewardBasis.GroupSubtotal, 1_000, 1_000)]
    [InlineData(RewardValueType.Fixed, RewardBasis.OrganiserItemsSubtotal, 15_000, 500)]
    public void ACreditAmount_ComesFromWhatIsLeftAfterTheDiscounts(RewardValueType type, RewardBasis basis, long maxAmount, long expected) =>
        GroupRewardMapping.OrganiserAmount(Rules(OrganiserRewardKind.Credit, type, basis, maxAmount: maxAmount), Tier, Priced(), [0, 2]).ShouldBe(expected);

    [Theory]
    [InlineData(OrganiserRewardKind.Instant)]
    [InlineData(OrganiserRewardKind.Credit)]
    public void WithoutATier_ThereIsNothing(OrganiserRewardKind kind) =>
        GroupRewardMapping.OrganiserAmount(Rules(kind, RewardValueType.Fixed, RewardBasis.GroupSubtotal), null, Priced(), [0]).ShouldBe(0);
}
