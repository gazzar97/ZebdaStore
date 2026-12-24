using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Platform.Contracts;
using Zebda.Application.Pricing;
using Zebda.Application.Pricing.Contracts;
using Zebda.Application.Pricing.Quotes;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Gamification.Campaigns;
using Zebda.Domain.Gamification.Evaluation;
using Zebda.Domain.Pricing;

namespace Zebda.Application.Tests.Gamification;

/// <summary>
/// P5 B2b AC 2: the decision about the group and the price of the order give the numbers of 08 §5.1 together. The mapping between them
/// is only for this test; B3 writes the real one.
/// </summary>
public sealed class GroupRewardInQuoteTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid CampaignId = Guid.CreateVersion7();
    private static readonly Guid Dairy = Guid.CreateVersion7();
    private static readonly Guid A = Guid.CreateVersion7();
    private static readonly Guid B = Guid.CreateVersion7();
    private static readonly Guid C = Guid.CreateVersion7();
    private static readonly Guid D = Guid.CreateVersion7();

    private static OrganiserReward Reward(OrganiserRewardKind kind, RewardBasis basis) => new()
    {
        Kind = kind,
        ValueType = RewardValueType.Percent,
        Basis = basis,
        Tiers = [new() { QualifyingMembers = 1, Value = 500 }, new() { QualifyingMembers = 2, Value = 800 }, new() { QualifyingMembers = 4, Value = 1200 }],
        MaxAmount = 15_000,
        CreditExpiryDays = 90,
    };

    private static CampaignRules Rules(OrganiserReward reward) => new()
    {
        Version = 1,
        Participation = new() { Rule = ParticipationRule.MinMemberSubtotal, MinMemberSubtotal = 10_000, EligibleProductIds = [], EligibleCategoryIds = [], MinEligibleQuantity = 1 },
        Eligibility = new() { Invitees = InviteeEligibility.AnyCustomer, MaxRewardedGroupsPerOrganiser = 3, PeriodDays = 30, MaxTimesSamePairRewarded = 2 },
        Group = new() { JoinWindowMinutes = 120, MaxMembers = 5, MaxMemberSubtotal = 100_000, MinQualifyingMembersToCheckout = 0 },
        OrganiserReward = reward,
        InviteeReward = null,
        Stackable = true,
    };

    /// <summary>The lines of 08 §5.1 with their owners; <paramref name="c"/> is what C has.</summary>
    private static (Guid Owner, QuoteLineInput Line)[] Lines(long c)
    {
        (Guid Owner, long Price, Guid Category)[] lines =
            [(A, 20_000, Dairy), (A, 10_000, Guid.CreateVersion7()), (B, 15_000, Guid.CreateVersion7()), (C, c, Guid.CreateVersion7()), (D, 12_000, Guid.CreateVersion7())];
        return [.. lines.Select((l, position) => (l.Owner, new QuoteLineInput(
            Guid.CreateVersion7(), Guid.CreateVersion7(), "منتج", "عبوة", null, [l.Category], l.Price, null, 1, position, null, LineAvailability.Available, null)))];
    }

    /// <summary>D has the organiser's phone, so only B, and C from 10,000, count.</summary>
    private static GroupEvaluation Evaluate(CampaignRules rules, (Guid Owner, QuoteLineInput Line)[] lines)
    {
        MemberFacts Member(Guid id, int joined, string device) => new(
            id,
            Now.AddMinutes(joined),
            IsAccountInactive: false,
            HasDeliveredOrder: false,
            CountedBefore: false,
            TimesRewardedWithOrganiser: 0,
            device,
            AccountsOnDevice: 1,
            [.. lines.Where(l => l.Owner == id).Select(l => new MemberLine(l.Line.VariantId, l.Line.ProductId, l.Line.CategoryPath, l.Line.Quantity, l.Line.UnitPrice, HasIssue: false))]);

        return new GroupOrderCampaignType().Evaluate(new GroupEvaluationInput(
            rules,
            new OrganiserFacts(IsAccountInactive: false, RewardedGroupsInPeriod: 0, "phone-a"),
            [Member(B, 1, "phone-b"), Member(C, 2, "phone-c"), Member(D, 3, "phone-a")],
            [],
            WebJoinsFromOneIp: 0,
            FraudLimits.Default));
    }

    private static QuoteGroupReward? ToQuote(CampaignRules rules, RewardTier? tier, (Guid Owner, QuoteLineInput Line)[] lines) =>
        tier is null || rules.OrganiserReward.Kind != OrganiserRewardKind.Instant
            ? null
            : new QuoteGroupReward(
                CampaignId,
                "مكافأة الطلب الجماعي",
                rules.OrganiserReward.ValueType == RewardValueType.Percent ? GroupRewardValueType.Percent : GroupRewardValueType.Fixed,
                tier.Value,
                rules.OrganiserReward.MaxAmount,
                rules.Stackable,
                rules.OrganiserReward.Basis == RewardBasis.GroupSubtotal ? null : [.. lines.Where(l => l.Owner == A).Select(l => l.Line.Position)]);

    private static Task<PricedQuote> PriceAsync((Guid Owner, QuoteLineInput Line)[] lines, QuoteGroupReward? reward, PromotionRule promotion)
    {
        var promotions = Substitute.For<IPromotionReader>();
        promotions.GetLiveAsync(Now, Arg.Any<CancellationToken>()).Returns([promotion]);
        var settings = Substitute.For<IAppSettings>();
        settings.GetDeliveryAsync(Arg.Any<CancellationToken>()).Returns(DeliverySettings.Default);
        settings.GetDiscountCapAsync(Arg.Any<CancellationToken>()).Returns(DiscountCapSettings.Default);
        var calculator = new CartQuoteCalculator(
            promotions, Substitute.For<IPromoCodeReader>(), Substitute.For<ICustomerOrderHistory>(), settings, Substitute.For<IRewardCreditReader>(), new FakeTimeProvider(Now));
        return calculator.PriceAsync(new CartQuoteInput(A, [.. lines.Select(l => l.Line)], null, UseCredit: false, reward), TestContext.Current.CancellationToken);
    }

    private static PromotionRule DairyPromotion() =>
        new(Guid.CreateVersion7(), "عرض الألبان", PromotionScope.Category, [Dairy], DiscountType.Percent, 1000, null, null, 1, true);

    private static RewardBasisAmounts Amounts(PricedQuote priced, (Guid Owner, QuoteLineInput Line)[] lines) => new(
        priced.Quote.Subtotal - priced.Quote.DiscountTotal,
        lines.Where(l => l.Owner == A).Sum(l => priced.Quote.Lines[l.Line.Position].LineSubtotal - priced.LineDiscounts.GetValueOrDefault(l.Line.Position)));

    [Theory]
    [InlineData(8_000, RewardBasis.GroupSubtotal, 500, 3_150, new long[] { 2_900, 500, 750, 400, 600 }, 59_850)] // example 1
    [InlineData(10_000, RewardBasis.GroupSubtotal, 800, 5_200, new long[] { 3_440, 800, 1_200, 800, 960 }, 59_800)] // example 2
    [InlineData(8_000, RewardBasis.OrganiserItemsSubtotal, 500, 1_400, new long[] { 2_900, 500 }, 61_600)] // example 3
    public async Task AnInstantReward_IsADiscountOfTheOrder(long c, RewardBasis basis, long tier, long reward, long[] lineDiscounts, long total)
    {
        var rules = Rules(Reward(OrganiserRewardKind.Instant, basis));
        var lines = Lines(c);

        var evaluation = Evaluate(rules, lines);
        var priced = await PriceAsync(lines, ToQuote(rules, evaluation.Tier, lines), DairyPromotion());

        evaluation.Tier!.Value.ShouldBe(tier);
        priced.Quote.Discounts.Select(d => (d.Source.ToString(), d.Amount)).ShouldBe([("Promotion", 2_000L), ("GroupReward", reward)]);
        priced.Quote.Discounts[1].SourceId.ShouldBe(CampaignId);
        priced.LineDiscounts.OrderBy(l => l.Key).Select(l => l.Value).ShouldBe(lineDiscounts); // promotion and reward
        priced.LineDiscounts.Keys.Order().ShouldBe(Enumerable.Range(0, lineDiscounts.Length));
        priced.Quote.DeliveryFee.ShouldBe(0);
        priced.Quote.Total.ShouldBe(total);
    }

    /// <summary>Example 8.</summary>
    [Theory]
    [InlineData(RewardBasis.GroupSubtotal, 3_150)]
    [InlineData(RewardBasis.OrganiserItemsSubtotal, 1_400)]
    public async Task ACreditReward_IsCalculatedFromTheQuote_AndDoesNotChangeIt(RewardBasis basis, long credit)
    {
        var rules = Rules(Reward(OrganiserRewardKind.Credit, basis));
        var lines = Lines(8_000);

        var evaluation = Evaluate(rules, lines);
        var priced = await PriceAsync(lines, ToQuote(rules, evaluation.Tier, lines), DairyPromotion());

        priced.Quote.Total.ShouldBe(63_000);
        Amounts(priced, lines).ShouldBe(new RewardBasisAmounts(63_000, 28_000));
        OrganiserCredit.Amount(rules.OrganiserReward, evaluation.Tier!, Amounts(priced, lines)).ShouldBe(credit);
    }

    /// <summary>Example 7: the cap leaves nothing for an instant reward, but it does not limit a credit (D-070).</summary>
    [Fact]
    public async Task AfterAPromotionOverTheCap_OnlyACreditIsLeft()
    {
        var instant = Rules(Reward(OrganiserRewardKind.Instant, RewardBasis.GroupSubtotal));
        var credit = Rules(Reward(OrganiserRewardKind.Credit, RewardBasis.GroupSubtotal));
        var promotion = new PromotionRule(Guid.CreateVersion7(), "عرض", PromotionScope.Cart, [], DiscountType.Percent, 4000, null, null, 1, true);
        (Guid Owner, QuoteLineInput Line) template = Lines(8_000)[0];
        var lines = new[] { (A, 10_000L), (A, 5_000L), (B, 15_000L) }
            .Select((l, position) => (l.Item1, template.Line with { UnitPrice = l.Item2, Position = position })).ToArray();
        var tier = Evaluate(instant, lines).Tier!;

        var withReward = await PriceAsync(lines, ToQuote(instant, tier, lines), promotion);
        var withCredit = await PriceAsync(lines, ToQuote(credit, tier, lines), promotion);

        tier.Value.ShouldBe(500);
        withReward.Quote.Discounts.ShouldHaveSingleItem().Amount.ShouldBe(9_000);
        withCredit.Quote.Discounts.ShouldHaveSingleItem().Amount.ShouldBe(9_000);
        OrganiserCredit.Amount(credit.OrganiserReward, tier, Amounts(withCredit, lines)).ShouldBe(1_050);
    }
}
