namespace Zebda.Domain.Pricing;

/// <summary>
/// The single pricing engine (04 §4.4) implementing 08 §7 with the algorithm of 08 §7.1 (D-044): sale prices,
/// automatic promotions per scope, promo code, group reward, the cross-source stacking options judged after the global
/// cap, reward credit and delivery. Pure and deterministic: integer arithmetic only, inputs are sorted internally
/// (lines by position, promotions by priority then id).
/// </summary>
public static class PricingEngine
{
    /// <summary>Discount label of a promo code (06 §1.2).</summary>
    public static string PromoCodeLabel(string code) => $"كود الخصم {code}";

    public static PricingResult Calculate(PricingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var cart = new CartState(input.Lines.OrderBy(l => l.Position).ToList());
        var promotions = input.Promotions.OrderBy(p => p.Priority).ThenBy(p => p.Id).ToList();
        var applicable = promotions.Where(cart.IsApplicable).ToList();
        var stackableOnly = applicable.Where(p => p.IsStackable).ToList();
        var cap = PricingMath.CapOf(cart.Subtotal, input.MaxDiscountBp);

        var code = input.PromoCode;
        var codeMeetsMinimum = code is not null && (code.MinSubtotal is null || cart.Subtotal >= code.MinSubtotal);
        var usableCode = codeMeetsMinimum ? code : null;

        // The ≤ 12 options of 08 §7.1, in tie-break order (P* before Pₛ, then code/group alone, then nothing).
        var options = new List<OptionResult>();
        foreach (var promotionSet in new[] { applicable, stackableOnly })
        {
            foreach (var (withCode, withGroup) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                Add(promotionSet, withCode, withGroup);
            }
        }

        Add(null, withCode: true, withGroup: false);
        Add(null, withCode: false, withGroup: true);
        Add(null, withCode: true, withGroup: true);
        Add(null, withCode: false, withGroup: false);

        var winner = options
            .OrderByDescending(o => o.Total)
            .ThenByDescending(o => o.PromotionsAmount)
            .ThenByDescending(o => o.CodeAmount)
            .ThenBy(o => o.Index)
            .First();

        var discounts = winner.Discounts.Select(d => d.ToApplied(cart.Lines)).ToList();
        var discountTotal = winner.Total;
        var outcome = PromoOutcome(code, codeMeetsMinimum, cart, winner);

        var payable = cart.Subtotal - discountTotal;
        var credit = input.UseCredit ? Math.Min(Math.Max(0, input.AvailableCredit), payable) : 0;

        var delivery = input.Delivery;
        var hasLines = cart.Lines.Count > 0;
        var deliveryFee = !hasLines || payable >= delivery.FreeThreshold ? 0 : delivery.FlatFee;
        var remaining = delivery.FlatFee == 0 ? 0 : Math.Max(0, delivery.FreeThreshold - payable);
        var meetsMinimum = hasLines && payable >= delivery.MinOrder;

        return new PricingResult(
            cart.Subtotal,
            discounts,
            discountTotal,
            credit,
            deliveryFee,
            remaining,
            cart.Subtotal - discountTotal - credit + deliveryFee,
            meetsMinimum,
            outcome);

        void Add(List<PromotionRule>? promotionSet, bool withCode, bool withGroup)
        {
            var option = Evaluate(cart, promotionSet, withCode ? usableCode : null, withGroup ? input.GroupReward : null, cap, options.Count);
            if (option is not null)
            {
                options.Add(option);
            }
            else
            {
                // Keep indices stable for the tie-break even when an option is invalid.
                options.Add(OptionResult.Invalid(options.Count));
            }
        }
    }

    private static PromoCodeOutcome PromoOutcome(PromoCodeRule? code, bool meetsMinimum, CartState cart, OptionResult winner)
    {
        if (code is null)
        {
            return PromoCodeOutcome.None;
        }

        if (!meetsMinimum || Compute(code.DiscountType, code.Value, code.MaxDiscount, cart.Subtotals, cart.All).Sum() == 0)
        {
            return PromoCodeOutcome.NotApplicable;
        }

        return winner.CodeAmount > 0 ? PromoCodeOutcome.Applied : PromoCodeOutcome.NotCombinable;
    }

    /// <summary>Steps 2–5 for one option; <c>null</c> when it combines a non-stackable source with another source.</summary>
    private static OptionResult? Evaluate(
        CartState cart,
        IReadOnlyList<PromotionRule>? promotionSet,
        PromoCodeRule? code,
        GroupRewardRule? group,
        long cap,
        int index)
    {
        var remaining = (long[])cart.Subtotals.Clone();
        var discounts = new List<DraftDiscount>();

        if (promotionSet is not null)
        {
            ApplyPromotions(cart, promotionSet, remaining, discounts);
        }

        var sources = discounts.Count > 0 ? 1 : 0;
        var stackable = discounts.All(d => d.IsStackable);

        if (code is not null)
        {
            var amounts = Compute(code.DiscountType, code.Value, code.MaxDiscount, remaining, cart.All);
            if (Take(DiscountSource.PromoCode, code.Id, PromoCodeLabel(code.Code), code.IsStackable, amounts, remaining, discounts))
            {
                sources++;
                stackable &= code.IsStackable;
            }
        }

        if (group is not null)
        {
            var amounts = GroupReward(group, cart.Lines, remaining);
            if (Take(DiscountSource.GroupReward, group.SourceId, group.Label, group.IsStackable, amounts, remaining, discounts))
            {
                sources++;
                stackable &= group.IsStackable;
            }
        }

        if (sources >= 2 && !stackable)
        {
            return null;
        }

        ApplyCap(discounts, cap);
        return new OptionResult(index, discounts);
    }

    /// <summary>Step 2: scopes <c>Product</c>, <c>Category</c>, <c>Cart</c>; per-line selection, then application by priority.</summary>
    private static void ApplyPromotions(CartState cart, IReadOnlyList<PromotionRule> promotionSet, long[] remaining, List<DraftDiscount> discounts)
    {
        foreach (var scope in new[] { PromotionScope.Product, PromotionScope.Category, PromotionScope.Cart })
        {
            var scoped = promotionSet.Where(p => p.Scope == scope).ToList();
            if (scoped.Count == 0)
            {
                continue;
            }

            var targets = scoped.ToDictionary(p => p.Id, cart.TargetMask);
            var alone = scoped.ToDictionary(p => p.Id, p => Compute(p.DiscountType, p.Value, p.MaxDiscount, remaining, targets[p.Id]));
            var selected = scoped.ToDictionary(p => p.Id, _ => new bool[cart.Lines.Count]);

            for (var line = 0; line < cart.Lines.Count; line++)
            {
                var candidates = scoped.Where(p => targets[p.Id][line]).ToList();
                if (candidates.Count == 0)
                {
                    continue;
                }

                if (candidates.All(p => p.IsStackable))
                {
                    candidates.ForEach(p => selected[p.Id][line] = true);
                    continue;
                }

                var best = candidates
                    .OrderByDescending(p => alone[p.Id][line])
                    .ThenBy(p => p.Priority)
                    .ThenBy(p => p.Id)
                    .First();
                selected[best.Id][line] = true;
            }

            foreach (var promotion in scoped)
            {
                var mask = selected[promotion.Id];
                var value = promotion.Value;
                if (promotion.DiscountType == DiscountType.Fixed && !mask.SequenceEqual(targets[promotion.Id]))
                {
                    // A fixed promotion that lost target lines is not increased on the others.
                    value = alone[promotion.Id].Where((_, line) => mask[line]).Sum();
                }

                var amounts = Compute(promotion.DiscountType, value, promotion.MaxDiscount, remaining, mask);
                Take(DiscountSource.Promotion, promotion.Id, promotion.Name, promotion.IsStackable, amounts, remaining, discounts);
            }
        }
    }

    /// <summary>
    /// One discount on the masked lines' remaining amounts: <c>Percent</c> → half-up per line, then the
    /// <paramref name="max"/> cap re-allocated proportionally; <c>Fixed</c> → <c>min(value, Σ rem)</c> allocated by <c>rem</c>.
    /// </summary>
    private static long[] Compute(DiscountType type, long value, long? max, long[] remaining, bool[] mask)
    {
        var weights = remaining.Select((rem, line) => mask[line] ? rem : 0).ToArray();
        if (type == DiscountType.Fixed)
        {
            return PricingMath.Allocate(Math.Clamp(value, 0, weights.Sum()), weights);
        }

        var basisPoints = (int)Math.Clamp(value, 0, PricingMath.FullBp);
        var amounts = weights.Select(w => PricingMath.PercentHalfUp(w, basisPoints)).ToArray();
        return Limit(amounts, max);
    }

    /// <summary>
    /// Step 4 (08 §5): percent of <c>Σ rem</c> or a fixed value, capped at <c>maxAmount</c>, allocated by <c>rem</c>; with
    /// <see cref="GroupRewardRule.OnlyPositions"/>, <c>rem</c> of the other lines counts as 0.
    /// </summary>
    private static long[] GroupReward(GroupRewardRule group, IReadOnlyList<PricingLine> lines, long[] remaining)
    {
        var weights = group.OnlyPositions is { } positions
            ? remaining.Select((rem, line) => positions.Contains(lines[line].Position) ? rem : 0).ToArray()
            : remaining;
        var basis = weights.Sum();
        var amount = group.ValueType == DiscountType.Percent
            ? PricingMath.PercentHalfUp(basis, (int)Math.Clamp(group.Value, 0, PricingMath.FullBp))
            : Math.Max(0, group.Value);
        if (group.MaxAmount is { } maxAmount)
        {
            amount = Math.Min(amount, maxAmount);
        }

        return PricingMath.Allocate(Math.Min(amount, basis), weights);
    }

    /// <summary>The cap of one discount: above <paramref name="max"/> it becomes <paramref name="max"/>, re-allocated by the uncapped amounts.</summary>
    private static long[] Limit(long[] amounts, long? max) =>
        max is { } cap && amounts.Sum() > cap ? PricingMath.Allocate(Math.Max(0, cap), amounts) : amounts;

    /// <summary>Records a discount with an amount &gt; 0 and lowers the remaining amounts.</summary>
    private static bool Take(
        DiscountSource source,
        Guid sourceId,
        string label,
        bool stackable,
        long[] amounts,
        long[] remaining,
        List<DraftDiscount> discounts)
    {
        if (amounts.Sum() == 0)
        {
            return false;
        }

        for (var line = 0; line < remaining.Length; line++)
        {
            remaining[line] -= amounts[line];
        }

        discounts.Add(new DraftDiscount(source, sourceId, label, stackable, amounts));
        return true;
    }

    /// <summary>Step 5: the excess over the cap is removed in reverse application order; trimmed-to-zero discounts are dropped.</summary>
    private static void ApplyCap(List<DraftDiscount> discounts, long cap)
    {
        var excess = discounts.Sum(d => d.Amount) - cap;
        for (var i = discounts.Count - 1; i >= 0 && excess > 0; i--)
        {
            var discount = discounts[i];
            var trim = Math.Min(excess, discount.Amount);
            discount.LineAmounts = PricingMath.Allocate(discount.Amount - trim, discount.LineAmounts);
            excess -= trim;
        }

        discounts.RemoveAll(d => d.Amount == 0);
    }

    private sealed class CartState
    {
        public CartState(IReadOnlyList<PricingLine> lines)
        {
            Lines = lines;
            Subtotals = lines.Select(l => l.LineSubtotal).ToArray();
            Subtotal = Subtotals.Sum();
            All = lines.Select(_ => true).ToArray();
        }

        public IReadOnlyList<PricingLine> Lines { get; }

        public long[] Subtotals { get; }

        public long Subtotal { get; }

        public bool[] All { get; }

        public bool[] TargetMask(PromotionRule promotion)
        {
            var ids = promotion.TargetIds.ToHashSet();
            return Lines.Select(line => promotion.Scope switch
            {
                PromotionScope.Product => ids.Contains(line.ProductId),
                PromotionScope.Category => line.CategoryPath.Any(ids.Contains),
                _ => true,
            }).ToArray();
        }

        /// <summary>≥ 1 target line and <c>min_subtotal</c> ≤ the step-1 subtotal of its target lines.</summary>
        public bool IsApplicable(PromotionRule promotion)
        {
            var mask = TargetMask(promotion);
            return mask.Any(t => t)
                && (promotion.MinSubtotal is null || Subtotals.Where((_, line) => mask[line]).Sum() >= promotion.MinSubtotal);
        }
    }

    private sealed class DraftDiscount(DiscountSource source, Guid sourceId, string label, bool isStackable, long[] lineAmounts)
    {
        public DiscountSource Source { get; } = source;

        public bool IsStackable { get; } = isStackable;

        public long[] LineAmounts { get; set; } = lineAmounts;

        public long Amount => LineAmounts.Sum();

        public AppliedDiscount ToApplied(IReadOnlyList<PricingLine> lines) =>
            new(
                Source,
                sourceId,
                label,
                Amount,
                lines.Select((line, index) => (line.Position, Amount: LineAmounts[index]))
                    .Where(l => l.Amount > 0)
                    .ToDictionary(l => l.Position, l => l.Amount));
    }

    private sealed class OptionResult(int index, IReadOnlyList<DraftDiscount> discounts)
    {
        public int Index { get; } = index;

        public IReadOnlyList<DraftDiscount> Discounts { get; } = discounts;

        public bool IsValid { get; private init; } = true;

        public long Total => IsValid ? Discounts.Sum(d => d.Amount) : -1;

        public long PromotionsAmount => Discounts.Where(d => d.Source == DiscountSource.Promotion).Sum(d => d.Amount);

        public long CodeAmount => Discounts.Where(d => d.Source == DiscountSource.PromoCode).Sum(d => d.Amount);

        public static OptionResult Invalid(int index) => new(index, []) { IsValid = false };
    }
}
