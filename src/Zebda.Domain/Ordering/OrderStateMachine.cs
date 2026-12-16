namespace Zebda.Domain.Ordering;

/// <summary>What the caller may do with an order now (state machine ∩ permissions, 06 §3.3).</summary>
public sealed record OrderActions(IReadOnlyList<OrderStatus> NextStatuses, bool CanCancel, bool CanReturn);

/// <summary>
/// The order state machine of 05 §6 and who may trigger each transition (D-051): the customer cancels from
/// <c>Pending</c>/<c>Confirmed</c>; an admin moves forward <c>Pending → Confirmed → Preparing → OutForDelivery →
/// Delivered</c>, cancels from <c>Pending</c> … <c>OutForDelivery</c> and returns from <c>Delivered</c>. There is no
/// automatic (<c>System</c>) transition in MVP.
/// </summary>
public static class OrderStateMachine
{
    /// <summary>The single admin forward step from <paramref name="status"/>, or <c>null</c>.</summary>
    public static OrderStatus? NextForward(OrderStatus status) => status switch
    {
        OrderStatus.Pending => OrderStatus.Confirmed,
        OrderStatus.Confirmed => OrderStatus.Preparing,
        OrderStatus.Preparing => OrderStatus.OutForDelivery,
        OrderStatus.OutForDelivery => OrderStatus.Delivered,
        _ => null,
    };

    /// <summary>The statuses <c>POST /admin/orders/{id}/status</c> accepts (06 §3.3).</summary>
    public static bool IsForwardTarget(OrderStatus status) =>
        status is OrderStatus.Confirmed or OrderStatus.Preparing or OrderStatus.OutForDelivery or OrderStatus.Delivered;

    /// <summary>The admin forward steps allowed now (at most one).</summary>
    public static IReadOnlyList<OrderStatus> NextAdminStatuses(OrderStatus status) =>
        NextForward(status) is { } next ? [next] : [];

    public static bool CanCustomerCancel(OrderStatus status) => status is OrderStatus.Pending or OrderStatus.Confirmed;

    public static bool CanAdminCancel(OrderStatus status) => IsOpen(status);

    public static bool CanReturn(OrderStatus status) => status == OrderStatus.Delivered;

    /// <summary>Undelivered and not cancelled: blocks account deletion (05 §5).</summary>
    public static bool IsOpen(OrderStatus status) =>
        status is OrderStatus.Pending or OrderStatus.Confirmed or OrderStatus.Preparing or OrderStatus.OutForDelivery;

    /// <summary>Whether <paramref name="actor"/> may move an order from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static bool CanTransition(OrderStatus from, OrderStatus to, OrderActorType actor) => (actor, to) switch
    {
        (OrderActorType.Customer, OrderStatus.Cancelled) => CanCustomerCancel(from),
        (OrderActorType.Admin, OrderStatus.Cancelled) => CanAdminCancel(from),
        (OrderActorType.Admin, OrderStatus.Returned) => CanReturn(from),
        (OrderActorType.Admin, _) => NextForward(from) == to,
        _ => false,
    };

    /// <summary>
    /// The actions offered to an admin: forward steps only with <paramref name="canChangeStatus"/> (<c>orders.status</c>),
    /// cancel/return only with <paramref name="canCancelOrReturn"/> (<c>orders.cancel</c>).
    /// </summary>
    public static OrderActions AvailableActions(OrderStatus status, bool canChangeStatus, bool canCancelOrReturn) => new(
        canChangeStatus ? NextAdminStatuses(status) : [],
        canCancelOrReturn && CanAdminCancel(status),
        canCancelOrReturn && CanReturn(status));
}
