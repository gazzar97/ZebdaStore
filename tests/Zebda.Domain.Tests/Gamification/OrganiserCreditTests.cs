using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;
using static Zebda.Domain.Tests.Gamification.CampaignTestData;

namespace Zebda.Domain.Tests.Gamification;

/// <summary>P5 B2a: the amount of a <c>Credit</c> reward (08 §5), examples 7 to 9.</summary>
public class OrganiserCreditTests
{
    private static OrganiserReward Credit(RewardValueType type, RewardBasis basis = RewardBasis.GroupSubtotal, long maxAmount = 15_000) =>
        Example().OrganiserReward with { Kind = OrganiserRewardKind.Credit, ValueType = type, Basis = basis, MaxAmount = maxAmount };

    [Theory]
    [InlineData(RewardBasis.GroupSubtotal, 500, 15_000, 63_000, 28_000, 3_150)] // example 7
    [InlineData(RewardBasis.OrganiserItemsSubtotal, 500, 15_000, 63_000, 28_000, 1_400)]
    [InlineData(RewardBasis.OrganiserItemsSubtotal, 1000, 5_050, 90_000, 28_571, 2_857)] // example 8
    [InlineData(RewardBasis.OrganiserItemsSubtotal, 1000, 5_050, 90_000, 60_000, 5_050)]
    [InlineData(RewardBasis.GroupSubtotal, 1250, 15_000, 12_340, 0, 1_543)] // 1,542.5 rounds up
    [InlineData(RewardBasis.OrganiserItemsSubtotal, 1000, 5_050, 90_000, 50_500, 5_050)]
    [InlineData(RewardBasis.OrganiserItemsSubtotal, 1000, 5_050, 90_000, 0, 0)]
    public void Percent_OfItsBasis_UpToTheMaximum(RewardBasis basis, long value, long maxAmount, long group, long organiser, long expected) =>
        OrganiserCredit.Amount(Credit(RewardValueType.Percent, basis, maxAmount), Tier(1, value), new(group, organiser)).ShouldBe(expected);

    [Theory]
    [InlineData(15_000, 5_000)] // example 9
    [InlineData(5_000, 5_000)]
    [InlineData(4_000, 4_000)]
    public void Fixed_IsNotLimitedByTheBasis(long maxAmount, long expected) =>
        OrganiserCredit.Amount(Credit(RewardValueType.Fixed, maxAmount: maxAmount), Tier(1, 5_000), new(3_000, 1_000)).ShouldBe(expected);

    [Fact]
    public void Instant_IsNotACredit() =>
        Should.Throw<ArgumentException>(() => OrganiserCredit.Amount(Example().OrganiserReward, Tier(1, 500), new(63_000, 28_000)));
}
