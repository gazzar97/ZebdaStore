using Zebda.Domain.Pricing;
using static Zebda.Domain.Tests.Pricing.PricingTestData;

namespace Zebda.Domain.Tests.Pricing;

/// <summary>
/// The worked examples of P3 AC 3 (08 §7.1), written before the engine. Default settings: flat 2500 / free 50 000 /
/// min 15 000 / cap 3000 bp unless stated.
/// </summary>
public class PricingEngineTests
{
    private static PricingResult Run(PricingInput input) => PricingEngine.Calculate(input);

    // a. No discounts.
    [Fact]
    public void A_NoDiscounts()
    {
        var result = Run(Input([Line(0, 3500, quantity: 2, salePrice: 3200), Line(1, 4500)]));

        result.Subtotal.ShouldBe(10_900);
        result.Discounts.ShouldBeEmpty();
        result.DiscountTotal.ShouldBe(0);
        result.DeliveryFee.ShouldBe(2500);
        result.FreeDeliveryRemaining.ShouldBe(39_100);
        result.Total.ShouldBe(13_400);
        result.MeetsMinimumOrder.ShouldBeFalse();
        result.PromoCodeOutcome.ShouldBe(PromoCodeOutcome.None);
    }

    // b. 06 §1.2 example.
    [Fact]
    public void B_StackableCategoryPromotionAndCode()
    {
        var promotion = Promotion(PromotionScope.Category, DiscountType.Percent, 1000, name: "خصم ١٠٪ على الألبان", targets: Dairy);
        var code = Code(DiscountType.Percent, 1000);

        var result = Run(Input([Line(0, 3500, quantity: 2, salePrice: 3200, categoryPath: Dairy)], [promotion], code));

        result.Subtotal.ShouldBe(6400);
        result.Discounts.Select(d => (d.Source, d.SourceId, d.Amount)).ShouldBe(
            [(DiscountSource.Promotion, promotion.Id, 640L), (DiscountSource.PromoCode, code.Id, 576L)]);
        result.Discounts[0].Label.ShouldBe("خصم ١٠٪ على الألبان");
        result.Discounts[1].Label.ShouldBe("كود الخصم ZEBDA10");
        result.DiscountTotal.ShouldBe(1216);
        result.DeliveryFee.ShouldBe(2500);
        result.FreeDeliveryRemaining.ShouldBe(44_816);
        result.Total.ShouldBe(7684);
        result.PromoCodeOutcome.ShouldBe(PromoCodeOutcome.Applied);
    }

    // c. Half-up.
    [Theory]
    [InlineData(1005, 101)]
    [InlineData(1004, 100)]
    public void C_PercentIsRoundedHalfUpPerLine(long price, long expected)
    {
        var result = Run(Input([Line(0, price)], [Promotion(PromotionScope.Cart, DiscountType.Percent, 1000)]));

        result.DiscountTotal.ShouldBe(expected);
    }

    // d. Allocation.
    [Fact]
    public void D_FixedCodeIsAllocatedByLargestRemainder()
    {
        var result = Run(Input([Line(0, 3333), Line(1, 3333), Line(2, 3334)], code: Code(DiscountType.Fixed, 1000)));

        var code = result.Discounts.ShouldHaveSingleItem();
        code.Amount.ShouldBe(1000);
        code.LineAmounts.OrderBy(l => l.Key).Select(l => l.Value).ShouldBe([333L, 333L, 334L]);
    }

    // e. max_discount.
    [Fact]
    public void E_MaxDiscountIsReallocatedProportionally()
    {
        var promotion = Promotion(PromotionScope.Cart, DiscountType.Percent, 5000, maxDiscount: 1000);

        var result = Run(Input([Line(0, 3000), Line(1, 1000)], [promotion], capBp: 10_000));

        var discount = result.Discounts.ShouldHaveSingleItem();
        discount.Amount.ShouldBe(1000);
        discount.LineAmounts[0].ShouldBe(750);
        discount.LineAmounts[1].ShouldBe(250);
    }

    // f. Same scope on one line.
    [Fact]
    public void F_NonStackableCandidate_OnlyTheBestApplies()
    {
        var a = Promotion(PromotionScope.Category, DiscountType.Percent, 1000, stackable: false, targets: Dairy);
        var b = Promotion(PromotionScope.Category, DiscountType.Fixed, 300, stackable: true, targets: Dairy);

        var result = Run(Input([Line(0, 5000, categoryPath: Dairy)], [a, b]));

        result.Discounts.Select(d => (d.SourceId, d.Amount)).ShouldBe([(a.Id, 500L)]);
    }

    [Fact]
    public void F_StackableCandidates_CompoundByPriority()
    {
        var ten = Promotion(PromotionScope.Category, DiscountType.Percent, 1000, priority: 1, targets: Dairy);
        var five = Promotion(PromotionScope.Category, DiscountType.Percent, 500, priority: 2, targets: Dairy);

        var result = Run(Input([Line(0, 5000, categoryPath: Dairy)], [five, ten]));

        result.Discounts.Select(d => (d.SourceId, d.Amount)).ShouldBe([(ten.Id, 500L), (five.Id, 225L)]);
        result.DiscountTotal.ShouldBe(725);
    }

    // g. Cross-source.
    [Fact]
    public void G_NonStackablePromotionWins_CodeIsNotCombinable()
    {
        var productId = Guid.CreateVersion7();
        var x = Promotion(PromotionScope.Product, DiscountType.Percent, 2000, stackable: false, targets: productId);
        var y = Promotion(PromotionScope.Cart, DiscountType.Percent, 1000, stackable: true);
        var z = Code(DiscountType.Percent, 1500, stackable: true);

        var result = Run(Input([Line(0, 10_000, productId: productId)], [x, y], z));

        result.Discounts.Select(d => (d.SourceId, d.Amount)).ShouldBe([(x.Id, 2000L), (y.Id, 800L)]);
        result.DiscountTotal.ShouldBe(2800);
        result.PromoCodeOutcome.ShouldBe(PromoCodeOutcome.NotCombinable);
        result.Total.ShouldBe(9700);
    }

    // h. Global cap.
    [Fact]
    public void H_CapTrimsTheCodeFirst()
    {
        var promotion = Promotion(PromotionScope.Cart, DiscountType.Percent, 2500);
        var code = Code(DiscountType.Fixed, 1000);

        var result = Run(Input([Line(0, 10_000)], [promotion], code));

        result.Discounts.Select(d => (d.Source, d.Amount)).ShouldBe([(DiscountSource.Promotion, 2500L), (DiscountSource.PromoCode, 500L)]);
        result.DiscountTotal.ShouldBe(3000);
        result.PromoCodeOutcome.ShouldBe(PromoCodeOutcome.Applied);
    }

    [Fact]
    public void H_CapTrimsTheGroupRewardBeforeTheCode()
    {
        var promotion = Promotion(PromotionScope.Cart, DiscountType.Percent, 2500);
        var code = Code(DiscountType.Fixed, 1000);
        var group = Group(DiscountType.Fixed, 400);

        var result = Run(Input([Line(0, 10_000)], [promotion], code, group));

        result.Discounts.Select(d => (d.Source, d.Amount)).ShouldBe([(DiscountSource.Promotion, 2500L), (DiscountSource.PromoCode, 500L)]);
        result.DiscountTotal.ShouldBe(3000);
    }

    [Fact]
    public void H_BelowTheCapNothingIsTrimmed()
    {
        var result = Run(Input([Line(0, 10_000)], [Promotion(PromotionScope.Cart, DiscountType.Percent, 2500)], Code(DiscountType.Fixed, 400)));

        result.Discounts.Select(d => d.Amount).ShouldBe([2500L, 400L]);
        result.DiscountTotal.ShouldBe(2900);
    }

    // i. Minimum subtotals.
    [Fact]
    public void I_PromotionMinimumIsTestedOnItsTargetLines()
    {
        var promotion = Promotion(PromotionScope.Category, DiscountType.Percent, 1000, minSubtotal: 10_000, targets: Dairy);

        var result = Run(Input([Line(0, 6000, categoryPath: Dairy), Line(1, 9000)], [promotion]));

        result.Discounts.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(19_999, PromoCodeOutcome.NotApplicable, 0)]
    [InlineData(20_000, PromoCodeOutcome.Applied, 2000)]
    public void I_CodeMinimumIsTestedOnTheSubtotal(long subtotal, PromoCodeOutcome outcome, long discount)
    {
        var result = Run(Input([Line(0, subtotal)], code: Code(DiscountType.Percent, 1000, minSubtotal: 20_000)));

        result.PromoCodeOutcome.ShouldBe(outcome);
        result.DiscountTotal.ShouldBe(discount);
    }

    // j. Delivery and minimum order.
    [Theory]
    [InlineData(50_000, 0, 0, true)]
    [InlineData(49_999, 2500, 1, true)]
    [InlineData(15_000, 2500, 35_000, true)]
    [InlineData(14_999, 2500, 35_001, false)]
    public void J_DeliveryAndMinimumOrderUseTheDiscountedSubtotal(long discounted, long fee, long remaining, bool meets)
    {
        // A fixed cart promotion of 1000 brings the subtotal down to "discounted".
        var result = Run(Input([Line(0, discounted + 1000)], [Promotion(PromotionScope.Cart, DiscountType.Fixed, 1000)]));

        result.DeliveryFee.ShouldBe(fee);
        result.FreeDeliveryRemaining.ShouldBe(remaining);
        result.MeetsMinimumOrder.ShouldBe(meets);
        result.Total.ShouldBe(discounted + fee);
    }

    [Fact]
    public void J_ZeroFlatFee_GivesNoFeeAndNoRemaining()
    {
        var result = Run(Input([Line(0, 1000)], delivery: DefaultDelivery with { FlatFee = 0 }));

        result.DeliveryFee.ShouldBe(0);
        result.FreeDeliveryRemaining.ShouldBe(0);
    }

    [Fact]
    public void J_NoPricedLine_GivesZeroFeeAndTotal()
    {
        var result = Run(Input([]));

        result.Subtotal.ShouldBe(0);
        result.DeliveryFee.ShouldBe(0);
        result.Total.ShouldBe(0);
        result.MeetsMinimumOrder.ShouldBeFalse();
    }

    // k. Credit hook.
    [Fact]
    public void K_CreditCoversAtMostThePayableBeforeDelivery()
    {
        var result = Run(Input([Line(0, 800)], credit: 1000, useCredit: true));

        result.CreditApplied.ShouldBe(800);
        result.DeliveryFee.ShouldBe(2500);
        result.Total.ShouldBe(2500);
    }

    [Fact]
    public void K_CreditIsIgnoredWithoutUseCredit() =>
        Run(Input([Line(0, 800)], credit: 1000, useCredit: false)).CreditApplied.ShouldBe(0);

    [Fact]
    public void K_CreditDoesNotChangeTheDeliveryTest()
    {
        var result = Run(Input([Line(0, 50_000)], credit: 10_000, useCredit: true));

        result.CreditApplied.ShouldBe(10_000);
        result.DeliveryFee.ShouldBe(0);
        result.FreeDeliveryRemaining.ShouldBe(0);
        result.Total.ShouldBe(40_000);
    }

    // l. Fixed promotion larger than its lines.
    [Fact]
    public void L_FixedPromotionIsLimitedToItsLines()
    {
        var result = Run(Input([Line(0, 3000)], [Promotion(PromotionScope.Cart, DiscountType.Fixed, 5000)], capBp: 10_000));

        result.DiscountTotal.ShouldBe(3000);
        result.Total.ShouldBe(2500);
    }

    [Fact]
    public void L_FixedPromotionIsTrimmedByTheDefaultCap() =>
        Run(Input([Line(0, 3000)], [Promotion(PromotionScope.Cart, DiscountType.Fixed, 5000)])).DiscountTotal.ShouldBe(900);

    // m. Order independence.
    [Fact]
    public void M_PromotionInputOrderDoesNotMatter()
    {
        var productId = Guid.CreateVersion7();
        var lines = new[] { Line(0, 7000, productId: productId, categoryPath: Dairy), Line(1, 12_000, categoryPath: Dairy), Line(2, 9000) };
        var promotions = new[]
        {
            Promotion(PromotionScope.Product, DiscountType.Percent, 1500, stackable: false, priority: 5, targets: productId),
            Promotion(PromotionScope.Category, DiscountType.Fixed, 700, priority: 3, targets: Dairy),
            Promotion(PromotionScope.Category, DiscountType.Percent, 800, stackable: false, priority: 3, targets: Dairy),
            Promotion(PromotionScope.Cart, DiscountType.Percent, 500, priority: 1, maxDiscount: 900),
        };
        var code = Code(DiscountType.Fixed, 1200);

        var forward = Run(Input(lines, promotions, code));
        var reverse = Run(Input(lines.Reverse().ToArray(), promotions.Reverse().ToArray(), code));

        Describe(reverse).ShouldBe(Describe(forward));
    }

    private static string Describe(PricingResult result) =>
        string.Join(
            " | ",
            result.Discounts.Select(d => $"{d.Source}:{d.SourceId}:{d.Amount}:{string.Join(',', d.LineAmounts.OrderBy(l => l.Key).Select(l => $"{l.Key}={l.Value}"))}"))
        + $" | {result.Subtotal} {result.DiscountTotal} {result.DeliveryFee} {result.Total} {result.PromoCodeOutcome}";
}
