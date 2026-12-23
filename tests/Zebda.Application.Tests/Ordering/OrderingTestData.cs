using Zebda.Application.Cart.Contracts;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Ordering;

namespace Zebda.Application.Tests.Ordering;

/// <summary>The P3 AC 3b-like example: 2 × 32.00 (sale) = 64.00, 10 % promotion 6.40, delivery 25.00 → 82.60.</summary>
internal static class OrderingTestData
{
    public static readonly DateTimeOffset Now = new(2026, 12, 13, 9, 0, 0, TimeSpan.Zero);

    public static readonly Guid VariantId = Guid.CreateVersion7();
    public static readonly Guid ProductId = Guid.CreateVersion7();
    public static readonly Guid PromotionId = Guid.CreateVersion7();

    public const long Subtotal = 6400;
    public const long Discount = 640;
    public const long DeliveryFee = 2500;
    public const long Total = Subtotal - Discount + DeliveryFee;

    public static OrderAddressSnapshot Address() =>
        new("البيت", "القاهرة", "مدينة نصر", "شارع عباس", "12", "3", "7", "بجوار المسجد", 30.0561m, 31.3301m);

    public static CheckoutCustomer Customer(CustomerAccountStatus status = CustomerAccountStatus.Active, bool withAddress = true) =>
        new(status, "أحمد علي", "+201001234567", withAddress ? Address() : null);

    public static QuoteLine Line(QuoteLineIssue? issue = null) =>
        new(VariantId, ProductId, "لبن", "1 لتر", null, 2, 3500, 3200, Subtotal, LineAvailability.Available, null, issue);

    public static Quote Quote(
        bool empty = false,
        QuoteLineIssue? issue = null,
        QuotePromoCode? promo = null,
        bool meetsMinimum = true,
        long creditApplied = 0,
        IReadOnlyList<QuoteDiscount>? discounts = null)
    {
        var lines = empty ? [] : new[] { Line(issue) };
        var applied = discounts ?? [new QuoteDiscount(DiscountSource.Promotion, PromotionId, "خصم 10% على الألبان", Discount)];
        var discountTotal = applied.Sum(d => d.Amount);
        return new Quote(
            lines,
            empty ? 0 : Subtotal,
            empty ? [] : applied,
            empty ? 0 : discountTotal,
            creditApplied,
            creditApplied + 1_000,
            empty ? 0 : DeliveryFee,
            50_000,
            50_000 - Subtotal,
            empty ? 0 : Subtotal - discountTotal - creditApplied + DeliveryFee,
            5_000,
            meetsMinimum,
            !empty && issue is null && meetsMinimum,
            promo);
    }

    public static CartCheckoutPricing CheckoutPricing(Quote quote, Guid? promoCodeId = null, long promoAmount = 0, long lineDiscount = Discount) =>
        new(
            quote,
            quote.Lines.Count == 0
                ? []
                : [new CheckoutLine(0, VariantId, ProductId, "لبن", "1 لتر", "MLK-1L", null, 3500, 3200, 2, Subtotal, lineDiscount)],
            promoCodeId,
            promoAmount);

    /// <summary>A placed order (one line of <see cref="VariantId"/> × 2, one promotion discount).</summary>
    public static Order PlacedOrder(Guid? customerId = null, Guid? orderId = null) =>
        Order.Place(new OrderPlacement(
            orderId ?? Guid.CreateVersion7(),
            "ZB-260001",
            customerId ?? Guid.CreateVersion7(),
            "أحمد علي",
            "+201001234567",
            new DeliveryAddressSnapshot("البيت", "القاهرة", "مدينة نصر", "شارع عباس", "12", "3", "7", null, 30_056_100, 31_330_100),
            [new OrderLineData(0, VariantId, ProductId, "لبن", "1 لتر", "MLK-1L", null, 3500, 3200, 2, Subtotal, Discount)],
            [new OrderDiscountData(OrderDiscountSource.Promotion, PromotionId, "خصم 10% على الألبان", Discount)],
            Subtotal,
            Discount,
            0,
            DeliveryFee,
            Total,
            null,
            null,
            "key-1",
            Now));
}
