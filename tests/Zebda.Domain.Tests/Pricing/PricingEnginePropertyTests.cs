using CsCheck;
using Zebda.Domain.Pricing;

namespace Zebda.Domain.Tests.Pricing;

/// <summary>
/// P3 AC 4 (P3.6): the invariants of 08 §7.1 over generated carts (1–50 lines, prices 1–100 000 000, quantities 1–999,
/// 0–8 promotions of any scope/type/stackability/cap, optional code and group reward on all or some lines, random settings). Each property runs
/// 2 000 cases; CsCheck shrinks a failure and prints its seed in the exception message.
/// </summary>
public class PricingEnginePropertyTests
{
    private const long Iterations = 2_000;

    private static readonly Guid[] Products = Enumerable.Range(1, 6).Select(i => new Guid($"0193b000-0000-7000-8000-0000000001{i:D2}")).ToArray();

    private static readonly Guid[] Categories = Enumerable.Range(1, 5).Select(i => new Guid($"0193b000-0000-7000-8000-0000000002{i:D2}")).ToArray();

    private static readonly Gen<PricingLine> LineGen =
        from price in Gen.Long[1, 100_000_000]
        from hasSale in Gen.Bool
        from saleSeed in Gen.Long[1, 100_000_000]
        from quantity in Gen.Int[1, 999]
        from product in Gen.Int[0, Products.Length - 1]
        from category in Gen.Int[0, Categories.Length - 1]
        from parent in Gen.Int[0, Categories.Length - 1]
        select new PricingLine(
            0,
            Guid.CreateVersion7(),
            Products[product],
            category == parent ? [Categories[category]] : [Categories[category], Categories[parent]],
            price,
            hasSale && price > 1 ? 1 + (saleSeed % (price - 1)) : null,
            quantity);

    private static readonly Gen<PromotionRule> PromotionGen =
        from scope in Gen.OneOf(PromotionScope.Cart, PromotionScope.Category, PromotionScope.Product)
        from type in Gen.OneOf(DiscountType.Percent, DiscountType.Fixed)
        from percent in Gen.Long[1, 10_000]
        from fixedValue in Gen.Long[1, 100_000_000]
        from smallFixed in Gen.Long[1, 50_000]
        from small in Gen.Bool
        from stackable in Gen.Bool
        from priority in Gen.Int[0, 5]
        from minSubtotal in Gen.Long[1, 100_000_000]
        from hasMin in Gen.Int[0, 3]
        from maxDiscount in Gen.Long[1, 100_000_000]
        from hasMax in Gen.Bool
        from targetSeed in Gen.Int[1, 63]
        select new PromotionRule(
            Guid.CreateVersion7(),
            "عرض",
            scope,
            scope switch
            {
                PromotionScope.Product => Pick(Products, targetSeed),
                PromotionScope.Category => Pick(Categories, targetSeed),
                _ => [],
            },
            type,
            type == DiscountType.Percent ? percent : small ? smallFixed : fixedValue,
            hasMin == 0 ? minSubtotal % 1_000_000 + 1 : null,
            type == DiscountType.Percent && hasMax ? maxDiscount % 1_000_000 + 1 : null,
            priority,
            stackable);

    private static readonly Gen<PromoCodeRule?> CodeGen =
        from present in Gen.Bool
        from type in Gen.OneOf(DiscountType.Percent, DiscountType.Fixed)
        from percent in Gen.Long[1, 10_000]
        from fixedValue in Gen.Long[1, 10_000_000]
        from stackable in Gen.Bool
        from minSubtotal in Gen.Long[1, 10_000_000]
        from hasMin in Gen.Bool
        from maxDiscount in Gen.Long[1, 10_000_000]
        from hasMax in Gen.Bool
        select present
            ? new PromoCodeRule(
                Guid.CreateVersion7(),
                "ZEBDA10",
                type,
                type == DiscountType.Percent ? percent : fixedValue,
                hasMin ? minSubtotal : null,
                type == DiscountType.Percent && hasMax ? maxDiscount : null,
                stackable)
            : null;

    private static readonly Gen<GroupRewardRule?> GroupGen =
        from present in Gen.Int[0, 2]
        from type in Gen.OneOf(DiscountType.Percent, DiscountType.Fixed)
        from percent in Gen.Long[1, 10_000]
        from fixedValue in Gen.Long[1, 10_000_000]
        from maxAmount in Gen.Long[1, 10_000_000]
        from hasMax in Gen.Bool
        from stackable in Gen.Bool
        select present == 0
            ? new GroupRewardRule(Guid.CreateVersion7(), "مكافأة", type, type == DiscountType.Percent ? percent : fixedValue, hasMax ? maxAmount : null, stackable)
            : null;

    /// <summary>No choice, no line, any lines or every line.</summary>
    private static Gen<int[]?> PositionsGen(int lines) =>
        from kind in Gen.Int[0, 3]
        from chosen in Gen.Bool.Array[lines]
        select kind switch
        {
            0 => null,
            1 => [],
            2 => Enumerable.Range(0, lines).Where(i => chosen[i]).ToArray(),
            _ => Enumerable.Range(0, lines).ToArray(),
        };

    private static readonly Gen<PricingInput> InputGen =
        from lines in LineGen.Array[1, 50]
        from promotions in PromotionGen.Array[0, 8]
        from code in CodeGen
        from reward in GroupGen
        from positions in PositionsGen(lines.Length)
        from credit in Gen.Long[0, 1_000_000_000]
        from useCredit in Gen.Bool
        from flatFee in Gen.Long[0, 100_000]
        from minOrder in Gen.Long[0, 10_000_000]
        from thresholdExtra in Gen.Long[0, 10_000_000]
        from capBp in Gen.Int[0, 10_000]
        select new PricingInput(
            lines.Select((line, index) => line with { Position = index }).ToList(),
            promotions,
            code,
            reward is null ? null : reward with { OnlyPositions = positions },
            credit,
            useCredit,
            new DeliveryRules(flatFee, Math.Min(10_000_000, minOrder + thresholdExtra), minOrder),
            capBp);

    private static void Check(Action<PricingInput> property) =>
        InputGen.Sample(property, writeLine: TestContext.Current.TestOutputHelper is { } output ? output.WriteLine : null, iter: Iterations, threads: 1, print: Describe);

    [Fact]
    public void EveryAmountIsNonNegative_AndTheTotalAddsUp() => Check(input =>
    {
        var result = PricingEngine.Calculate(input);

        result.Subtotal.ShouldBe(input.Lines.Sum(l => l.LineSubtotal));
        result.Discounts.ShouldAllBe(d => d.Amount > 0 && d.LineAmounts.Values.All(a => a > 0));
        result.DiscountTotal.ShouldBeGreaterThanOrEqualTo(0);
        result.CreditApplied.ShouldBeGreaterThanOrEqualTo(0);
        result.FreeDeliveryRemaining.ShouldBeGreaterThanOrEqualTo(0);
        result.Total.ShouldBeGreaterThanOrEqualTo(0);
        result.Total.ShouldBe(result.Subtotal - result.DiscountTotal - result.CreditApplied + result.DeliveryFee);
    });

    [Fact]
    public void LineAllocations_SumExactly_AndNeverExceedTheLine() => Check(input =>
    {
        var result = PricingEngine.Calculate(input);

        foreach (var discount in result.Discounts)
        {
            discount.LineAmounts.Values.Sum().ShouldBe(discount.Amount);
        }

        result.Discounts.Sum(d => d.LineAmounts.Values.Sum()).ShouldBe(result.DiscountTotal);
        foreach (var line in input.Lines)
        {
            result.Discounts.Sum(d => d.LineAmounts.GetValueOrDefault(line.Position)).ShouldBeLessThanOrEqualTo(line.LineSubtotal);
        }
    });

    [Fact]
    public void DiscountTotal_RespectsTheGlobalCap_AndEachOwnCap() => Check(input =>
    {
        var result = PricingEngine.Calculate(input);

        result.DiscountTotal.ShouldBeLessThanOrEqualTo(PricingMath.CapOf(result.Subtotal, input.MaxDiscountBp));
        foreach (var discount in result.Discounts)
        {
            var max = discount.Source switch
            {
                DiscountSource.Promotion => input.Promotions.Single(p => p.Id == discount.SourceId) is var p && p.DiscountType == DiscountType.Fixed ? p.Value : p.MaxDiscount,
                DiscountSource.PromoCode => input.PromoCode!.DiscountType == DiscountType.Fixed ? input.PromoCode.Value : input.PromoCode.MaxDiscount,
                _ => input.GroupReward!.MaxAmount,
            };
            if (max is { } limit)
            {
                discount.Amount.ShouldBeLessThanOrEqualTo(limit);
            }
        }
    });

    [Fact]
    public void Credit_AndDelivery_FollowTheirRules() => Check(input =>
    {
        var result = PricingEngine.Calculate(input);
        var discounted = result.Subtotal - result.DiscountTotal;

        result.CreditApplied.ShouldBeLessThanOrEqualTo(discounted);
        if (!input.UseCredit)
        {
            result.CreditApplied.ShouldBe(0);
        }

        result.DeliveryFee.ShouldBeOneOf(0, input.Delivery.FlatFee);
        result.DeliveryFee.ShouldBe(discounted >= input.Delivery.FreeThreshold ? 0 : input.Delivery.FlatFee);
        result.MeetsMinimumOrder.ShouldBe(discounted >= input.Delivery.MinOrder);
    });

    [Fact]
    public void Result_IsDeterministic_AndIndependentOfInputOrder() => Check(input =>
    {
        var first = Describe(PricingEngine.Calculate(input));
        var random = new Random(input.Lines.Count * 31 + input.Promotions.Count);
        var shuffled = input with
        {
            Lines = input.Lines.OrderBy(_ => random.Next()).ToList(),
            Promotions = input.Promotions.OrderBy(_ => random.Next()).ToList(),
        };

        Describe(PricingEngine.Calculate(input)).ShouldBe(first);
        Describe(PricingEngine.Calculate(shuffled)).ShouldBe(first);
    });

    [Fact]
    public void AGroupReward_LiesOnlyOnChosenPositions() => Check(input =>
    {
        if (input.GroupReward?.OnlyPositions is { } positions)
        {
            PricingEngine.Calculate(input).Discounts.Where(d => d.Source == DiscountSource.GroupReward)
                .SelectMany(d => d.LineAmounts.Keys).ShouldAllBe(p => positions.Contains(p));
        }
    });

    [Fact]
    public void AllPositions_AreTheSameAsNoChoice() => Check(input =>
    {
        PricingInput On(IReadOnlyCollection<int>? positions) => input with { GroupReward = input.GroupReward! with { OnlyPositions = positions } };

        if (input.GroupReward is not null)
        {
            var all = Describe(PricingEngine.Calculate(On(null)));
            Describe(PricingEngine.Calculate(On([.. input.Lines.Select(l => l.Position)]))).ShouldBe(all);
            Describe(PricingEngine.Calculate(On([.. input.Lines.Select(l => l.Position), 999]))).ShouldBe(all);
        }
    });

    /// <summary>Otherwise the two properties above could pass without a reward on some lines.</summary>
    [Fact]
    public void TheGenerator_ReachesARewardOnSomeLines()
    {
        var some = 0;
        Check(input =>
        {
            if (input.GroupReward?.OnlyPositions is { Count: > 0 } positions && positions.Count < input.Lines.Count
                && PricingEngine.Calculate(input).Discounts.Any(d => d.Source == DiscountSource.GroupReward))
            {
                some++;
            }
        });

        some.ShouldBeGreaterThan(20);
    }

    [Fact]
    public void WithoutAnyDiscountSource_TheTotalIsSubtotalPlusDelivery() => Check(input =>
    {
        var plain = input with { Promotions = [], PromoCode = null, GroupReward = null, AvailableCredit = 0 };

        var result = PricingEngine.Calculate(plain);

        result.Discounts.ShouldBeEmpty();
        result.DiscountTotal.ShouldBe(0);
        result.CreditApplied.ShouldBe(0);
        result.Total.ShouldBe(result.Subtotal + result.DeliveryFee);
        result.PromoCodeOutcome.ShouldBe(PromoCodeOutcome.None);
    });

    private static Guid[] Pick(Guid[] pool, int seed) =>
        pool.Where((_, index) => (seed & (1 << index)) != 0).DefaultIfEmpty(pool[0]).ToArray();

    private static string Describe(PricingInput input) =>
        $"lines=[{string.Join("; ", input.Lines.Select(l => $"#{l.Position} p={l.ProductId.ToString()[^2..]} c={string.Join('/', l.CategoryPath.Select(c => c.ToString()[^2..]))} {l.UnitPrice}/{l.UnitSalePrice}x{l.Quantity}"))}] "
        + $"promotions=[{string.Join("; ", input.Promotions.Select(p => $"{p.Scope} {p.DiscountType} {p.Value} min={p.MinSubtotal} max={p.MaxDiscount} prio={p.Priority} stack={p.IsStackable} targets={string.Join('/', p.TargetIds.Select(t => t.ToString()[^2..]))}"))}] "
        + $"code={input.PromoCode} group={input.GroupReward} positions={(input.GroupReward?.OnlyPositions is { } positions ? $"[{string.Join(',', positions)}]" : "all")} credit={input.AvailableCredit}/{input.UseCredit} delivery={input.Delivery} cap={input.MaxDiscountBp}";

    private static string Describe(PricingResult result) =>
        string.Join(
            " | ",
            result.Discounts.Select(d => $"{d.Source}:{d.SourceId}:{d.Amount}:{string.Join(',', d.LineAmounts.OrderBy(l => l.Key).Select(l => $"{l.Key}={l.Value}"))}"))
        + $" | {result.Subtotal} {result.DiscountTotal} {result.CreditApplied} {result.DeliveryFee} {result.FreeDeliveryRemaining} {result.Total} {result.MeetsMinimumOrder} {result.PromoCodeOutcome}";
}
