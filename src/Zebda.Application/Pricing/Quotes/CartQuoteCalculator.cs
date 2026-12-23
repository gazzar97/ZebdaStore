using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Platform.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Pricing;
using ContractDiscountSource = Zebda.Application.Pricing.Contracts.DiscountSource;
using DomainDiscountSource = Zebda.Domain.Pricing.DiscountSource;

namespace Zebda.Application.Pricing.Quotes;

/// <summary>
/// Builds the <see cref="Quote"/> of a cart (06 §1.2) with the single <see cref="PricingEngine"/>: live promotions,
/// the promo code after its status checks (in order: unknown / not <c>Active</c> / outside its window → <c>Invalid</c>;
/// total or per-customer limit → <c>LimitReached</c>; new-customers-only for a returning customer →
/// <c>NotApplicable</c>; then the engine), settings <c>delivery</c>/<c>discountCap</c> and the reward credit, which
/// is always reported but used only with <c>useCredit</c>. A group reward is passed on as it is. Only lines without an issue are priced. The quote never fails because of a promo code.
/// </summary>
internal sealed class CartQuoteCalculator(
    IPromotionReader promotions,
    IPromoCodeReader promoCodes,
    ICustomerOrderHistory orderHistory,
    IAppSettings settings,
    IRewardCreditReader credit,
    TimeProvider timeProvider) : ICartQuoteCalculator
{
    public const string AppliedMessage = "تم تطبيق كود الخصم";
    public const string InvalidMessage = "كود الخصم غير صحيح أو انتهت صلاحيته";
    public const string LimitReachedMessage = "تم استخدام كود الخصم الحد الأقصى من المرات";
    public const string NewCustomersOnlyMessage = "كود الخصم للعملاء الجدد فقط";
    public const string NotApplicableMessage = "كود الخصم لا ينطبق على سلتك الحالية";
    public const string NotCombinableMessage = "لا يمكن استخدام كود الخصم مع العروض الحالية، طبّقنا الخصم الأفضل لك";

    public async Task<PricedQuote> PriceAsync(CartQuoteInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Lines.DistinctBy(l => l.Position).Count() != input.Lines.Count)
        {
            throw new ArgumentException("Two lines have the same position.", nameof(input));
        }

        var now = timeProvider.GetUtcNow();
        var ordered = input.Lines.OrderBy(l => l.Position).ToList();
        var priced = ordered.Where(l => l.Issue is null).ToList();

        var (code, rule, earlyStatus) = string.IsNullOrWhiteSpace(input.PromoCode)
            ? (null, null, null)
            : await CheckCodeAsync(input.PromoCode, input.CustomerId, now, cancellationToken);

        var delivery = await settings.GetDeliveryAsync(cancellationToken);
        var cap = await settings.GetDiscountCapAsync(cancellationToken);
        var creditAvailable = await credit.GetAvailableAsync(input.CustomerId, cancellationToken);
        IReadOnlyList<PromotionRule> live = priced.Count == 0 ? [] : await promotions.GetLiveAsync(now, cancellationToken);

        var result = PricingEngine.Calculate(new PricingInput(
            priced.Select(l => new PricingLine(l.Position, l.VariantId, l.ProductId, l.CategoryPath, l.UnitPrice, l.UnitSalePrice, l.Quantity)).ToList(),
            live,
            rule,
            input.GroupReward is null ? null : ToRule(input.GroupReward),
            input.UseCredit ? creditAvailable : 0,
            input.UseCredit,
            new DeliveryRules(delivery.FlatFee, delivery.FreeThreshold, delivery.MinOrder),
            cap.MaxPercentBp));

        var promoCode = code is null ? null : Describe(code, earlyStatus, result.PromoCodeOutcome);
        var quote = new Quote(
            ordered.Select(l => new QuoteLine(
                l.VariantId,
                l.ProductId,
                l.ProductName,
                l.VariantName,
                l.ImageUrl,
                l.Quantity,
                l.UnitPrice,
                l.UnitSalePrice,
                (l.UnitSalePrice ?? l.UnitPrice) * l.Quantity,
                l.Availability,
                l.MaxPerOrder,
                l.Issue)).ToList(),
            result.Subtotal,
            result.Discounts.Select(d => new QuoteDiscount(ToContract(d.Source), d.SourceId, d.Label, d.Amount)).ToList(),
            result.DiscountTotal,
            result.CreditApplied,
            creditAvailable,
            result.DeliveryFee,
            delivery.FreeThreshold,
            result.FreeDeliveryRemaining,
            result.Total,
            delivery.MinOrder,
            result.MeetsMinimumOrder,
            result.MeetsMinimumOrder && ordered.All(l => l.Issue is null),
            promoCode);

        var lineDiscounts = new Dictionary<int, long>();
        foreach (var (position, amount) in result.Discounts.SelectMany(d => d.LineAmounts))
        {
            lineDiscounts[position] = lineDiscounts.GetValueOrDefault(position) + amount;
        }

        var applied = promoCode?.Status == QuotePromoCodeStatus.Applied ? rule : null;
        return new PricedQuote(
            quote,
            lineDiscounts,
            applied?.Id,
            applied is null ? 0 : result.Discounts.Where(d => d.Source == DomainDiscountSource.PromoCode).Sum(d => d.Amount));
    }

    /// <summary>The status checks that run before the engine; a <c>null</c> status means "let the engine decide".</summary>
    private async Task<(string Code, PromoCodeRule? Rule, (QuotePromoCodeStatus Status, string Message)? Early)> CheckCodeAsync(
        string raw,
        Guid customerId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var normalized = PromoCodeFormat.Normalize(raw);
        if (normalized is null)
        {
            return (raw.Trim().ToUpperInvariant(), null, (QuotePromoCodeStatus.Invalid, InvalidMessage));
        }

        var code = await promoCodes.FindAsync(normalized, cancellationToken);
        if (code is null || !MarketingLifecycle.IsLive(code.Status, code.StartsAt, code.EndsAt, now))
        {
            return (normalized, null, (QuotePromoCodeStatus.Invalid, InvalidMessage));
        }

        if ((code.UsageLimitTotal is { } total && code.TimesRedeemed >= total)
            || await promoCodes.CountAppliedRedemptionsAsync(code.Rule.Id, customerId, cancellationToken) >= code.UsageLimitPerCustomer)
        {
            return (normalized, null, (QuotePromoCodeStatus.LimitReached, LimitReachedMessage));
        }

        if (code.NewCustomersOnly && await orderHistory.HasNonCancelledOrderAsync(customerId, cancellationToken))
        {
            return (normalized, null, (QuotePromoCodeStatus.NotApplicable, NewCustomersOnlyMessage));
        }

        return (normalized, code.Rule, null);
    }

    private static QuotePromoCode Describe(string code, (QuotePromoCodeStatus Status, string Message)? early, PromoCodeOutcome outcome)
    {
        if (early is { } status)
        {
            return new QuotePromoCode(code, status.Status, status.Message);
        }

        return outcome switch
        {
            PromoCodeOutcome.Applied => new QuotePromoCode(code, QuotePromoCodeStatus.Applied, AppliedMessage),
            PromoCodeOutcome.NotCombinable => new QuotePromoCode(code, QuotePromoCodeStatus.NotCombinable, NotCombinableMessage),
            _ => new QuotePromoCode(code, QuotePromoCodeStatus.NotApplicable, NotApplicableMessage),
        };
    }

    private static GroupRewardRule ToRule(QuoteGroupReward reward) => new(
        reward.SourceId,
        reward.Label,
        reward.ValueType == GroupRewardValueType.Percent ? DiscountType.Percent : DiscountType.Fixed,
        reward.Value,
        reward.MaxAmount,
        reward.IsStackable,
        reward.OnlyPositions);

    private static ContractDiscountSource ToContract(DomainDiscountSource source) => source switch
    {
        DomainDiscountSource.Promotion => ContractDiscountSource.Promotion,
        DomainDiscountSource.PromoCode => ContractDiscountSource.PromoCode,
        _ => ContractDiscountSource.GroupReward,
    };
}
