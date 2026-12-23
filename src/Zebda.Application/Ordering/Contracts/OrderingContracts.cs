using Zebda.Domain.Common;

namespace Zebda.Application.Ordering.Contracts;

/// <summary>An order status as other modules see it (mirrors the Ordering domain enum, which stays internal to Ordering).</summary>
public enum OrderStatusKind
{
    Pending,
    Confirmed,
    Preparing,
    OutForDelivery,
    Delivered,
    Cancelled,
    Returned,
}

/// <summary>Who made an order change.</summary>
public enum OrderActorKind
{
    Customer,
    Admin,
    System,
}

/// <summary>Quantity of one variant over the whole order (aggregated, 05 §3.2).</summary>
public sealed record OrderStockLine(Guid VariantId, int Quantity);

/// <summary>Order number and payer name snapshot of an order (promo-code redemptions tab, 06 §3.5).</summary>
public sealed record OrderReference(Guid OrderId, string OrderNumber, string CustomerName);

/// <summary>Order numbers and customer names for other modules' admin views.</summary>
public interface IOrderReferences
{
    /// <returns>Known ids only.</returns>
    Task<IReadOnlyDictionary<Guid, OrderReference>> GetAsync(IReadOnlyCollection<Guid> orderIds, CancellationToken cancellationToken);
}

/// <summary>Integration event: an order was placed (no consumer in P4; P5 Gamification/Rewards).</summary>
public sealed record OrderPlaced(Guid OrderId, Guid CustomerId, string OrderNumber, long Total, DateTimeOffset PlacedAt) : IDomainEvent;

/// <summary>Integration event: every status change after placement (Notifications in P4 Part B).</summary>
public sealed record OrderStatusChanged(
    Guid OrderId,
    Guid CustomerId,
    string OrderNumber,
    OrderStatusKind? From,
    OrderStatusKind To,
    OrderActorKind Actor,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>Integration event: the order reached <c>Delivered</c> (Identity sets <c>first_delivered_order_at</c>).</summary>
public sealed record OrderDelivered(Guid OrderId, Guid CustomerId, DateTimeOffset DeliveredAt) : IDomainEvent;

/// <summary>Integration event: the order was cancelled (Catalog restores stock, Pricing reverses the promo-code use, Rewards gives the credit back).</summary>
public sealed record OrderCancelled(
    Guid OrderId,
    Guid CustomerId,
    IReadOnlyList<OrderStockLine> Lines,
    OrderActorKind CancelledBy,
    DateTimeOffset OccurredAt) : IDomainEvent;

/// <summary>Integration event: the delivered order was returned (stock, promo-code use and credit as for a cancellation).</summary>
public sealed record OrderReturned(Guid OrderId, Guid CustomerId, IReadOnlyList<OrderStockLine> Lines, DateTimeOffset OccurredAt) : IDomainEvent;
