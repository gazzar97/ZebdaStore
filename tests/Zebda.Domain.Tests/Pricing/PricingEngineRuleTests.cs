using Zebda.Domain.Pricing;
using static Zebda.Domain.Tests.Pricing.PricingTestData;

namespace Zebda.Domain.Tests.Pricing;

/// <summary>Further 08 §7.1 rules beyond the worked examples (selection ties, lost lines, sources, group reward hook).</summary>
public class PricingEngineRuleTests
{
    private static PricingResult Run(PricingInput input) => PricingEngine.Calculate(input);

    [Fact]
    public void Calculate_RejectsNull() => Should.Throw<ArgumentNullException>(() => PricingEngine.Calculate(null!));

    [Fact]
    public void FixedPromotionThatLostALine_IsNotIncreasedOnTheOthers()
    {
        var a = Promotion(PromotionScope.Category, DiscountType.Percent, 1000, stackable: false, priority: 1, targets: Dairy);
        var b = Promotion(PromotionScope.Category, DiscountType.Fixed, 300, priority: 2, targets: [Dairy, Other]);

        var result = Run(Input([Line(0, 5000, categoryPath: Dairy), Line(1, 5000, categoryPath: Other)], [a, b]));

        result.Discounts.Select(d => (d.SourceId, d.Amount)).ShouldBe([(a.Id, 500L), (b.Id, 150L)]);
        result.Discounts[1].LineAmounts.Keys.ShouldBe([1]);
    }

    [Fact]
    public void EqualNonStackableCandidates_GoToTheLowerPriorityThenId()
    {
        var late = Promotion(PromotionScope.Cart, DiscountType.Fixed, 500, stackable: false, priority: 2);
        var early = Promotion(PromotionScope.Cart, DiscountType.Fixed, 500, stackable: false, priority: 1);

        Run(Input([Line(0, 5000)], [late, early])).Discounts.Single().SourceId.ShouldBe(early.Id);
    }

    [Fact]
    public void OtherScopesStillCombine_WithANonStackablePromotion()
    {
        var productId = Guid.CreateVersion7();
        var product = Promotion(PromotionScope.Product, DiscountType.Fixed, 100, stackable: false, targets: productId);
        var category = Promotion(PromotionScope.Category, DiscountType.Fixed, 100, stackable: false, targets: Dairy);
        var cart = Promotion(PromotionScope.Cart, DiscountType.Fixed, 100, stackable: false);

        var result = Run(Input([Line(0, 10_000, productId: productId, categoryPath: Dairy)], [cart, category, product]));

        result.Discounts.Select(d => d.SourceId).ShouldBe([product.Id, category.Id, cart.Id]);
    }

    [Fact]
    public void NonStackableCode_WinsAloneWhenLarger()
    {
        var promotion = Promotion(PromotionScope.Cart, DiscountType.Percent, 500);
        var code = Code(DiscountType.Percent, 2000, stackable: false);

        var result = Run(Input([Line(0, 10_000)], [promotion], code));

        result.Discounts.Select(d => (d.Source, d.Amount)).ShouldBe([(DiscountSource.PromoCode, 2000L)]);
        result.PromoCodeOutcome.ShouldBe(PromoCodeOutcome.Applied);
    }

    [Fact]
    public void NonStackableCode_LosesToLargerPromotions()
    {
        var promotion = Promotion(PromotionScope.Cart, DiscountType.Percent, 2500);
        var code = Code(DiscountType.Fixed, 1000, stackable: false);

        var result = Run(Input([Line(0, 10_000)], [promotion], code));

        result.DiscountTotal.ShouldBe(2500);
        result.PromoCodeOutcome.ShouldBe(PromoCodeOutcome.NotCombinable);
    }

    [Fact]
    public void Code_WithoutPricedLines_IsNotApplicable() =>
        Run(Input([], code: Code(DiscountType.Fixed, 1000))).PromoCodeOutcome.ShouldBe(PromoCodeOutcome.NotApplicable);

    [Fact]
    public void PercentCode_RespectsItsMaxDiscount()
    {
        var result = Run(Input([Line(0, 6000), Line(1, 4000)], code: Code(DiscountType.Percent, 2000, maxDiscount: 1000)));

        result.Discounts.Single().LineAmounts.ShouldBe(new Dictionary<int, long> { [0] = 600, [1] = 400 });
    }

    [Fact]
    public void ProductPromotion_WithoutTargetLines_DoesNotApply() =>
        Run(Input([Line(0, 5000)], [Promotion(PromotionScope.Product, DiscountType.Percent, 1000, targets: Guid.CreateVersion7())])).Discounts.ShouldBeEmpty();

    [Fact]
    public void PercentGroupReward_UsesTheRemainingBasis_AndItsMaxAmount()
    {
        var promotion = Promotion(PromotionScope.Cart, DiscountType.Percent, 1000);
        var group = Group(DiscountType.Percent, 500, maxAmount: 300);

        var result = Run(Input([Line(0, 10_000)], [promotion], group: group));

        result.Discounts.Select(d => (d.Source, d.Amount)).ShouldBe([(DiscountSource.Promotion, 1000L), (DiscountSource.GroupReward, 300L)]);
        result.Discounts[1].Label.ShouldBe("مكافأة الطلب الجماعي");
    }

    [Fact]
    public void GroupReward_IsCompoundedAfterTheCode()
    {
        var result = Run(Input([Line(0, 10_000)], code: Code(DiscountType.Percent, 1000), group: Group(DiscountType.Percent, 500)));

        result.Discounts.Select(d => d.Amount).ShouldBe([1000L, 450L]);
    }

    [Fact]
    public void NonStackableGroupReward_IsAloneOrNotAtAll()
    {
        var promotion = Promotion(PromotionScope.Cart, DiscountType.Percent, 1000);

        Run(Input([Line(0, 10_000)], [promotion], group: Group(DiscountType.Fixed, 1500, stackable: false)))
            .Discounts.Select(d => d.Source).ShouldBe([DiscountSource.GroupReward]);
        Run(Input([Line(0, 10_000)], [promotion], group: Group(DiscountType.Fixed, 500, stackable: false)))
            .Discounts.Select(d => d.Source).ShouldBe([DiscountSource.Promotion]);
    }

    /// <summary>P5 B2b: the 08 §5.1 group; lines 0 and 1 are the organiser's, and only line 0 is dairy.</summary>
    private static PricingLine[] GroupLines(long c = 8_000) =>
        [Line(0, 20_000, categoryPath: Dairy), Line(1, 10_000), Line(2, 15_000), Line(3, c), Line(4, 12_000)];

    /// <summary>A 10,000 and 5,000, B 15,000.</summary>
    private static PricingLine[] SmallGroupLines() => [Line(0, 10_000), Line(1, 5_000), Line(2, 15_000)];

    private static PromotionRule DairyPromotion() => Promotion(PromotionScope.Category, DiscountType.Percent, 1000, targets: Dairy);

    private static PromotionRule CartPromotion(long value) => Promotion(PromotionScope.Cart, DiscountType.Percent, value);

    /// <summary><c>Promotion 2000</c>, <c>GroupReward 1400: 0=900 1=500</c>.</summary>
    private static string[] Discounts(PricingResult result) =>
        [.. result.Discounts.Select(d => $"{d.Source} {d.Amount}{(d.Source == DiscountSource.GroupReward ? $": {string.Join(' ', d.LineAmounts.OrderBy(l => l.Key).Select(l => $"{l.Key}={l.Value}"))}" : string.Empty)}")];

    [Theory]
    [InlineData(8_000, 500, null, "GroupReward 3150: 0=900 1=500 2=750 3=400 4=600", 59_850)] // example 1 (08 §5.1)
    [InlineData(10_000, 800, null, "GroupReward 5200: 0=1440 1=800 2=1200 3=800 4=960", 59_800)] // example 2 (08 §5.1)
    [InlineData(8_000, 500, new[] { 0, 1 }, "GroupReward 1400: 0=900 1=500", 61_600)] // example 3
    [InlineData(8_000, 500, new[] { 1, 0, 1, 7 }, "GroupReward 1400: 0=900 1=500", 61_600)] // any order, twice, and one that is not priced
    public void GroupReward_AfterThePromotion(long c, long value, int[]? positions, string reward, long total)
    {
        var group = Group(DiscountType.Percent, value, maxAmount: 15_000) with { OnlyPositions = positions };

        var result = Run(Input(GroupLines(c), [DairyPromotion()], group: group));

        Discounts(result).ShouldBe(["Promotion 2000", reward]);
        result.DeliveryFee.ShouldBe(0);
        result.Total.ShouldBe(total);
    }

    /// <summary>Example 4: the same variant of two people is two lines.</summary>
    [Theory]
    [InlineData(null, "GroupReward 1000: 0=333 1=667")]
    [InlineData(new[] { 0 }, "GroupReward 1000: 0=1000")]
    public void GroupReward_OnOneVariantOfTwoPeople(int[]? positions, string expected)
    {
        var first = Line(0, 3_333);

        var result = Run(Input([first, first with { Position = 1, Quantity = 2 }], group: Group(DiscountType.Fixed, 1_000) with { OnlyPositions = positions }));

        Discounts(result).ShouldBe([expected]);
    }

    /// <summary>Example 5.</summary>
    [Fact]
    public void GroupReward_TrimmedByTheCap_StaysOnItsLines()
    {
        var group = Group(DiscountType.Fixed, 3_000) with { OnlyPositions = [0, 1] };

        Discounts(Run(Input(SmallGroupLines(), [CartPromotion(2500)], group: group))).ShouldBe(["Promotion 7500", "GroupReward 1500: 0=1000 1=500"]);
    }

    /// <summary>Examples 6 and 6b.</summary>
    [Theory]
    [InlineData(800, false, "Promotion 3000")]
    [InlineData(1000, false, "Promotion 3000")]
    [InlineData(1200, false, "GroupReward 3600: 0=1200 1=600 2=1800")]
    [InlineData(800, true, "Promotion 3000", "GroupReward 2160: 0=720 1=360 2=1080")]
    public void GroupReward_AgainstAPromotion(long value, bool stackable, params string[] expected) =>
        Discounts(Run(Input(SmallGroupLines(), [CartPromotion(1000)], group: Group(DiscountType.Percent, value, stackable)))).ShouldBe(expected);

    /// <summary>Example 7: the credit of the same case is in the joined test of the Application layer.</summary>
    [Fact]
    public void GroupReward_AfterAPromotionOverTheCap_IsZero()
    {
        var result = Run(Input(SmallGroupLines(), [CartPromotion(4000)], group: Group(DiscountType.Percent, 500)));

        Discounts(result).ShouldBe(["Promotion 9000"]);
    }

    /// <summary>Examples 9 and 10, and what limits a reward on chosen lines.</summary>
    [Theory]
    [InlineData(DiscountType.Percent, 500, null, new int[0])]
    [InlineData(DiscountType.Fixed, 500, null, new[] { 7 })]
    [InlineData(DiscountType.Fixed, 16_000, null, new[] { 1 }, "GroupReward 5000: 1=5000")]
    [InlineData(DiscountType.Percent, 500, 600L, new[] { 0, 1 }, "GroupReward 600: 0=400 1=200")]
    public void GroupReward_OnChosenLines(DiscountType type, long value, long? maxAmount, int[] positions, params string[] expected) =>
        Discounts(Run(Input(SmallGroupLines(), group: Group(type, value, maxAmount: maxAmount) with { OnlyPositions = positions }))).ShouldBe(expected);

    /// <summary>A line that is not priced leaves a gap, so the position is not the index.</summary>
    [Fact]
    public void GroupReward_ChoosesByPosition_NotByIndex() =>
        Discounts(Run(Input([Line(4, 15_000), Line(1, 10_000), Line(2, 5_000)], group: Group(DiscountType.Fixed, 300) with { OnlyPositions = [0, 1, 2] })))
            .ShouldBe(["GroupReward 300: 1=200 2=100"]);

    /// <summary>B2b verdict: 1.5 rounds up once for the whole reward, not per line and not down.</summary>
    [Fact]
    public void GroupReward_IsRoundedOnceForAllLines() =>
        Discounts(Run(Input([Line(0, 10), Line(1, 10), Line(2, 10)], group: Group(DiscountType.Percent, 500)))).ShouldBe(["GroupReward 2: 0=1 1=1"]); // the third line gets 0

    /// <summary>B2b verdict: the reward is calculated on what the promotion and then the code have left.</summary>
    [Theory]
    [InlineData(null, "0=405 1=203 2=607", 1_215, 6_915, 25_585)]
    [InlineData(new[] { 0, 1 }, "0=405 1=203", 608, 6_308, 26_192)] // 607.5 rounds up
    public void GroupReward_AfterThePromotionAndTheCode(int[]? positions, string rewardLines, long reward, long discountTotal, long total)
    {
        var group = Group(DiscountType.Percent, 500) with { OnlyPositions = positions };

        var result = Run(Input(SmallGroupLines(), [CartPromotion(1000)], Code(DiscountType.Percent, 1000), group: group));

        result.Discounts.Select(d => $"{d.Source} {d.Amount}: {string.Join(' ', d.LineAmounts.OrderBy(l => l.Key).Select(l => $"{l.Key}={l.Value}"))}").ShouldBe(
            ["Promotion 3000: 0=1000 1=500 2=1500", "PromoCode 2700: 0=900 1=450 2=1350", $"GroupReward {reward}: {rewardLines}"]);
        result.DiscountTotal.ShouldBe(discountTotal);
        result.Total.ShouldBe(total);
    }

    [Fact]
    public void Ties_PreferTheLargerPromotionsAmount()
    {
        // Promotions 1000 vs code 1000 (both non-stackable): equal totals → promotions win.
        var promotion = Promotion(PromotionScope.Cart, DiscountType.Fixed, 1000, stackable: false);
        var code = Code(DiscountType.Fixed, 1000, stackable: false);

        var result = Run(Input([Line(0, 10_000)], [promotion], code));

        result.Discounts.Single().Source.ShouldBe(DiscountSource.Promotion);
        result.PromoCodeOutcome.ShouldBe(PromoCodeOutcome.NotCombinable);
    }

    [Fact]
    public void Cap_TrimsPromotionsFromTheLastApplied()
    {
        var first = Promotion(PromotionScope.Cart, DiscountType.Fixed, 2000, priority: 1);
        var second = Promotion(PromotionScope.Cart, DiscountType.Fixed, 2000, priority: 2);

        var result = Run(Input([Line(0, 10_000)], [first, second]));

        result.Discounts.Select(d => (d.SourceId, d.Amount)).ShouldBe([(first.Id, 2000L), (second.Id, 1000L)]);
    }

    [Fact]
    public void ZeroCap_DropsEveryDiscount()
    {
        var result = Run(Input([Line(0, 10_000)], [Promotion(PromotionScope.Cart, DiscountType.Percent, 1000)], capBp: 0));

        result.Discounts.ShouldBeEmpty();
        result.DiscountTotal.ShouldBe(0);
    }

    [Fact]
    public void NegativeCredit_IsTreatedAsZero() =>
        Run(Input([Line(0, 1000)], credit: -5, useCredit: true)).CreditApplied.ShouldBe(0);

    [Fact]
    public void PromoCodeLabel_IsArabic() => PricingEngine.PromoCodeLabel("ZEBDA10").ShouldBe("كود الخصم ZEBDA10");
}
