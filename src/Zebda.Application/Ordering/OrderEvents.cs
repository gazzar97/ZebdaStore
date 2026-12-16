using Zebda.Application.Abstractions;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Ordering;

namespace Zebda.Application.Ordering;

/// <summary>Maps the domain's <see cref="OrderTransition"/>s to the integration events of 05 §6 and writes them to the outbox.</summary>
internal static class OrderEvents
{
    /// <summary><c>OrderStatusChanged</c> for every transition, plus <c>OrderDelivered</c> / <c>OrderCancelled</c> / <c>OrderReturned</c>.</summary>
    public static void Publish(IOutbox outbox, Order order)
    {
        foreach (var transition in order.Transitions)
        {
            outbox.Enqueue(new OrderStatusChanged(
                order.Id,
                order.CustomerId,
                order.OrderNumber,
                transition.From is { } from ? ToKind(from) : null,
                ToKind(transition.To),
                ToKind(transition.Actor),
                transition.OccurredAt));

            if (transition.IsDelivery)
            {
                outbox.Enqueue(new OrderDelivered(order.Id, order.CustomerId, transition.OccurredAt));
            }
            else if (transition.IsCancellation)
            {
                outbox.Enqueue(new OrderCancelled(order.Id, order.CustomerId, StockLines(order), ToKind(transition.Actor), transition.OccurredAt));
            }
            else if (transition.IsReturn)
            {
                outbox.Enqueue(new OrderReturned(order.Id, order.CustomerId, StockLines(order), transition.OccurredAt));
            }
        }

        order.ClearTransitions();
    }

    public static OrderStatusKind ToKind(OrderStatus status) => (OrderStatusKind)(int)status;

    public static OrderActorKind ToKind(OrderActorType actor) => (OrderActorKind)(int)actor;

    private static IReadOnlyList<OrderStockLine> StockLines(Order order) =>
        order.AggregatedLines().Select(l => new OrderStockLine(l.VariantId, l.Quantity)).ToList();
}
