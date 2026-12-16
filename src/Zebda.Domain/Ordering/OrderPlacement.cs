namespace Zebda.Domain.Ordering;

/// <summary>One priced cart line as checkout hands it to <see cref="Order.Place"/> (snapshots at placement).</summary>
public sealed record OrderLineData(
    int Position,
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string VariantName,
    string Sku,
    Guid? ImageId,
    long UnitPrice,
    long? UnitSalePrice,
    int Quantity,
    long LineSubtotal,
    long LineDiscount);

/// <summary>One applied discount in application order.</summary>
public sealed record OrderDiscountData(OrderDiscountSource Source, Guid? SourceId, string Label, long Amount);

/// <summary>Everything checkout knows about a new order (06 §2.5).</summary>
/// <param name="Id">Generated before placement (stock movements and the redemption reference it).</param>
public sealed record OrderPlacement(
    Guid Id,
    string OrderNumber,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    DeliveryAddressSnapshot DeliveryAddress,
    IReadOnlyList<OrderLineData> Lines,
    IReadOnlyList<OrderDiscountData> Discounts,
    long Subtotal,
    long DiscountTotal,
    long CreditApplied,
    long DeliveryFee,
    long Total,
    string? PromoCode,
    string? Notes,
    string IdempotencyKey,
    DateTimeOffset PlacedAt);

/// <summary>
/// A status change made on a loaded order and not yet published. The application maps it to the integration events of
/// 05 §6: <c>OrderStatusChanged</c> always, plus <c>OrderDelivered</c> / <c>OrderCancelled</c> / <c>OrderReturned</c>.
/// </summary>
public sealed record OrderTransition(OrderStatus? From, OrderStatus To, OrderActorType Actor, DateTimeOffset OccurredAt)
{
    public bool IsDelivery => To == OrderStatus.Delivered;

    public bool IsCancellation => To == OrderStatus.Cancelled;

    public bool IsReturn => To == OrderStatus.Returned;
}
