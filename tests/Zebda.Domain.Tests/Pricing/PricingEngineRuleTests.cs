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
