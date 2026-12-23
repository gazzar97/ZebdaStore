using System.Text.Json.Serialization;
using Zebda.Application.Common.Paging;
using Zebda.Domain.Ordering;

namespace Zebda.Application.Ordering;

/// <summary><c>POST /orders</c> body (06 §2.5). <c>useCredit</c> (default <c>true</c>) pays with the available reward credit.</summary>
public sealed record PlaceOrderRequest(Guid? AddressId, string? PromoCode = null, bool? UseCredit = null, string? Notes = null, long? ExpectedTotal = null);

/// <summary><c>201</c> of <c>POST /orders</c> (+ <c>Location</c>).</summary>
public sealed record PlaceOrderResponse(Guid OrderId, string OrderNumber, OrderStatus Status, long Total);

/// <param name="IdempotencyKey">The request's <c>Idempotency-Key</c>, stored on the order (second guard, D-047).</param>
public sealed record PlaceOrderCommand(Guid CustomerId, string IdempotencyKey, PlaceOrderRequest Request);

/// <summary>Customer cancel and admin cancel/return body: <c>reason</c> required, trimmed, 1–300.</summary>
public sealed record CancelOrderRequest(string? Reason);

public sealed record CancelOrderCommand(Guid CustomerId, Guid OrderId, CancelOrderRequest Request);

/// <summary><c>GET /orders</c>: <c>status</c> = an <c>OrderStatus</c> name (case-insensitive) or empty.</summary>
public sealed record ListOrdersQuery(Guid CustomerId, string? Status = null, int Page = 1, int PageSize = Paging.DefaultPageSize)
{
    public OrderStatus? StatusFilter => OrderStatusFilter.TryParse(Status, out var status) ? status : null;
}

public sealed record GetOrderQuery(Guid CustomerId, Guid OrderId);

/// <summary>An item of <c>GET /orders</c> (06 §2.5).</summary>
public sealed record OrderSummary(Guid Id, string OrderNumber, OrderStatus Status, DateTime PlacedAt, long Total, int ItemCount, string? ImageUrl);

public sealed record OrderItemResponse(
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string VariantName,
    string? ImageUrl,
    int Quantity,
    long UnitPrice,
    long? UnitSalePrice,
    long LineSubtotal);

public sealed record OrderDiscountResponse(OrderDiscountSource Source, string Label, long Amount);

/// <summary>The address snapshot as the customer sees it (no coordinates, no id).</summary>
public sealed record OrderAddressResponse(
    string Label,
    string Governorate,
    string CityArea,
    string? Street,
    string? Building,
    string? Floor,
    string? Apartment,
    string? Landmark);

public sealed record OrderTimelineEntry(OrderStatus Status, DateTime At);

/// <summary><c>GET /orders/{id}</c> (06 §2.5): snapshot values only.</summary>
public sealed record OrderDetails(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    DateTime PlacedAt,
    IReadOnlyList<OrderItemResponse> Items,
    IReadOnlyList<OrderDiscountResponse> Discounts,
    long Subtotal,
    long DiscountTotal,
    long CreditApplied,
    long DeliveryFee,
    long Total,
    string? PromoCode,
    string? Notes,
    OrderAddressResponse DeliveryAddress,
    IReadOnlyList<OrderTimelineEntry> Timeline,
    bool CanCancel,
    string? CancellationReason);

/// <summary>
/// <c>GET /admin/orders</c> (06 §3.3): <c>status</c> repeatable (<c>OrderStatus</c> names), <c>from</c> inclusive /
/// <c>to</c> exclusive on <c>placedAt</c>, <c>q</c> phone / order number / name, <c>isGroup</c>, <c>customerId</c>.
/// </summary>
public sealed record AdminListOrdersQuery(
    IReadOnlyList<string>? Status = null,
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    string? Q = null,
    bool? IsGroup = null,
    Guid? CustomerId = null,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize)
{
    public IReadOnlyList<OrderStatus> StatusFilter =>
        (Status ?? []).Select(s => OrderStatusFilter.TryParse(s, out var status) ? status : null).OfType<OrderStatus>().Distinct().ToList();
}

public sealed record AdminGetOrderQuery(Guid Id);

/// <summary><c>GET /admin/customers/{id}/orders</c> (06 §3.4): the customer's orders, newest first; unknown customer → 404.</summary>
public sealed record AdminListCustomerOrdersQuery(Guid CustomerId, int Page = 1, int PageSize = Paging.DefaultPageSize);

/// <summary>An item of <c>GET /admin/orders</c> and <c>GET /admin/customers/{id}/orders</c>; the phone is masked per 06 §3.3.</summary>
public sealed record AdminOrderListItem(
    Guid Id,
    string OrderNumber,
    DateTime PlacedAt,
    OrderStatus Status,
    Guid CustomerId,
    string CustomerName,
    string CustomerPhone,
    int ItemCount,
    long Total,
    bool IsGroup);

public sealed record AdminOrderCustomer(Guid Id, string Name, string Phone);

/// <summary>The address snapshot; without <c>customers.pii</c> only label, governorate and area are set (06 §3.3).</summary>
public sealed record AdminOrderAddress(
    string Label,
    string Governorate,
    string CityArea,
    string? Street,
    string? Building,
    string? Floor,
    string? Apartment,
    string? Landmark,
    decimal? Latitude,
    decimal? Longitude);

public sealed record AdminOrderItem(
    Guid VariantId,
    Guid ProductId,
    string ProductName,
    string VariantName,
    string Sku,
    string? ImageUrl,
    int Quantity,
    long UnitPrice,
    long? UnitSalePrice,
    long LineSubtotal,
    long LineDiscount);

public sealed record AdminOrderDiscount(OrderDiscountSource Source, Guid? SourceId, string Label, long Amount);

public sealed record AdminOrderHistoryEntry(OrderStatus? FromStatus, OrderStatus ToStatus, OrderActorType ActorType, string? ActorName, string? Reason, DateTime At);

/// <summary><c>GET /admin/orders/{id}</c> (06 §3.3) with the actions the caller may take now.</summary>
public sealed record AdminOrderDetails(
    Guid Id,
    string OrderNumber,
    OrderStatus Status,
    bool IsGroup,
    DateTime PlacedAt,
    DateTime? ConfirmedAt,
    DateTime? DeliveredAt,
    DateTime? CancelledAt,
    DateTime? ReturnedAt,
    AdminOrderCustomer Customer,
    AdminOrderAddress DeliveryAddress,
    string? Notes,
    IReadOnlyList<AdminOrderItem> Items,
    IReadOnlyList<AdminOrderDiscount> Discounts,
    long Subtotal,
    long DiscountTotal,
    long CreditApplied,
    long DeliveryFee,
    long Total,
    string? PromoCode,
    string? CancellationReason,
    IReadOnlyList<AdminOrderHistoryEntry> History,
    IReadOnlyList<OrderStatus> NextStatuses,
    bool CanCancel,
    bool CanReturn);

/// <summary><c>POST /admin/orders/{id}/status</c>: <c>toStatus</c> ∈ Confirmed, Preparing, OutForDelivery, Delivered; <c>reason</c> optional ≤ 300.</summary>
public sealed record AdminChangeOrderStatusRequest(string? ToStatus, string? Reason = null)
{
    [JsonIgnore]
    public OrderStatus? Target => OrderStatusFilter.TryParse(ToStatus, out var status) ? status : null;
}

/// <summary><c>POST /admin/orders/{id}/cancel</c> and <c>/return</c>: <c>reason</c> required 1–300.</summary>
public sealed record AdminOrderReasonRequest(string? Reason);

public sealed record AdminChangeOrderStatusCommand(Guid OrderId, AdminChangeOrderStatusRequest Request);

public sealed record AdminCancelOrderCommand(Guid OrderId, AdminOrderReasonRequest Request);

public sealed record AdminReturnOrderCommand(Guid OrderId, AdminOrderReasonRequest Request);

/// <summary>Case-insensitive <c>OrderStatus</c> names only (no numbers); empty = no filter.</summary>
public static class OrderStatusFilter
{
    public static bool TryParse(string? value, out OrderStatus? status)
    {
        status = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var trimmed = value.Trim();
        if (trimmed.Any(char.IsDigit) || !Enum.TryParse<OrderStatus>(trimmed, ignoreCase: true, out var parsed))
        {
            return false;
        }

        status = parsed;
        return true;
    }
}
