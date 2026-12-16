using Zebda.Domain.Ordering;

namespace Zebda.Domain.Tests.Ordering;

internal static class OrderTestData
{
    public static readonly DateTimeOffset PlacedAt = new(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);

    public static readonly Guid CustomerId = Guid.CreateVersion7();

    public static readonly Guid AdminId = Guid.CreateVersion7();

    public static readonly Guid VariantA = new("00000000-0000-0000-0000-00000000000a");

    public static readonly Guid VariantB = new("00000000-0000-0000-0000-00000000000b");

    public static DeliveryAddressSnapshot Address() =>
        new("البيت", "القاهرة", "مدينة نصر", "شارع عباس العقاد", "12", "3", "7", "بجوار البنك", 30_056_100, 31_330_100);

    /// <summary>The P3 AC 3b order: dairy line 6400, 10 % promotion 640, ZEBDA10 576, delivery 2500 → total 7684.</summary>
    public static OrderPlacement Placement(Action<PlacementBuilder>? configure = null)
    {
        var builder = new PlacementBuilder();
        configure?.Invoke(builder);
        return builder.Build();
    }

    internal sealed class PlacementBuilder
    {
        public Guid Id { get; set; } = Guid.CreateVersion7();

        public List<OrderLineData> Lines { get; } =
        [
            new(0, VariantB, Guid.CreateVersion7(), "لبن كامل الدسم", "١ لتر", "MLK-1L", Guid.CreateVersion7(), 3500, 3200, 2, 6400, 1216),
        ];

        public List<OrderDiscountData> Discounts { get; } =
        [
            new(OrderDiscountSource.Promotion, Guid.CreateVersion7(), "خصم ١٠٪ على الألبان", 640),
            new(OrderDiscountSource.PromoCode, Guid.CreateVersion7(), "كود الخصم ZEBDA10", 576),
        ];

        public long Subtotal { get; set; } = 6400;

        public long DiscountTotal { get; set; } = 1216;

        public long CreditApplied { get; set; }

        public long DeliveryFee { get; set; } = 2500;

        public long Total { get; set; } = 7684;

        public string? PromoCode { get; set; } = "ZEBDA10";

        public string? Notes { get; set; } = "  الدور التالت  ";

        public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("D");

        public OrderPlacement Build() => new(
            Id,
            "ZB-260001",
            CustomerId,
            "أحمد علي",
            "+201001234567",
            Address(),
            Lines,
            Discounts,
            Subtotal,
            DiscountTotal,
            CreditApplied,
            DeliveryFee,
            Total,
            PromoCode,
            Notes,
            IdempotencyKey,
            PlacedAt);
    }
}
