using Zebda.Domain.Common;

namespace Zebda.Domain.Ordering;

/// <summary>
/// An order (aggregate root of items, discounts and status history; 05 §3.5). Not <see cref="IAuditable"/>: the status
/// history is its audit trail. Amounts are piastres.
/// </summary>
public sealed class Order : Entity
{
    public const int MaxNotesLength = 300;

    public const int MaxReasonLength = 300;

    public const int MinQuantity = 1;

    public const int MaxQuantity = 999;

    /// <summary>The customer name snapshot after anonymisation (05 §3.5).</summary>
    public const string DeletedCustomerName = "عميل محذوف";

    private readonly List<OrderItem> _items = [];
    private readonly List<OrderDiscount> _discounts = [];
    private readonly List<OrderStatusHistoryEntry> _history = [];
    private readonly List<OrderTransition> _transitions = [];

    private Order()
    {
    }

    private Order(Guid id)
        : base(id)
    {
    }

    public string OrderNumber { get; private set; } = string.Empty;

    /// <summary>The payer (Identity customer id, no FK).</summary>
    public Guid CustomerId { get; private set; }

    /// <summary>Always <c>null</c> in P4 (group checkout is P5).</summary>
    public Guid? GroupOrderId { get; private set; }

    public OrderStatus Status { get; private set; }

    public DeliveryAddressSnapshot DeliveryAddress { get; private set; } = null!;

    public string CustomerName { get; private set; } = string.Empty;

    public string CustomerPhone { get; private set; } = string.Empty;

    public long Subtotal { get; private set; }

    public long DiscountTotal { get; private set; }

    public long CreditApplied { get; private set; }

    public long DeliveryFee { get; private set; }

    public long Total { get; private set; }

    public string? PromoCode { get; private set; }

    public string? Notes { get; private set; }

    public DateTimeOffset PlacedAt { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    public DateTimeOffset? DeliveredAt { get; private set; }

    public DateTimeOffset? CancelledAt { get; private set; }

    public DateTimeOffset? ReturnedAt { get; private set; }

    public string? CancellationReason { get; private set; }

    public string IdempotencyKey { get; private set; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; private set; }

    public IReadOnlyList<OrderItem> Items => _items;

    public IReadOnlyList<OrderDiscount> Discounts => _discounts;

    /// <summary>The status history in time order (loaded by the details queries and the transition handlers).</summary>
    public IReadOnlyList<OrderStatusHistoryEntry> History => _history;

    /// <summary>Status changes made since the order was created or loaded (not persisted); see <see cref="OrderTransition"/>.</summary>
    public IReadOnlyList<OrderTransition> Transitions => _transitions;

    /// <summary>Whether the last transition to <c>Cancelled</c> was the customer's (only then the customer sees the reason, D-051).</summary>
    public bool CancelledByCustomer =>
        Status == OrderStatus.Cancelled && _history.LastOrDefault(h => h.ToStatus == OrderStatus.Cancelled)?.ActorType == OrderActorType.Customer;

    /// <summary>
    /// Creates the order from the checkout data, with its placement history row (<c>null → Pending</c>, actor
    /// <c>Customer</c>). Inconsistent data (05 §4 rule 10 sums, ranges) is a programming error and throws.
    /// </summary>
    public static Order Place(OrderPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        Validate(placement);

        var order = new Order(placement.Id)
        {
            OrderNumber = placement.OrderNumber,
            CustomerId = placement.CustomerId,
            Status = OrderStatus.Pending,
            DeliveryAddress = placement.DeliveryAddress,
            CustomerName = placement.CustomerName,
            CustomerPhone = placement.CustomerPhone,
            Subtotal = placement.Subtotal,
            DiscountTotal = placement.DiscountTotal,
            CreditApplied = placement.CreditApplied,
            DeliveryFee = placement.DeliveryFee,
            Total = placement.Total,
            PromoCode = string.IsNullOrWhiteSpace(placement.PromoCode) ? null : placement.PromoCode.Trim(),
            Notes = NormalizeNotes(placement.Notes),
            PlacedAt = placement.PlacedAt,
            IdempotencyKey = placement.IdempotencyKey,
            UpdatedAt = placement.PlacedAt,
        };

        foreach (var line in placement.Lines.OrderBy(l => l.Position))
        {
            order._items.Add(new OrderItem(order.Id, line, placement.CustomerId));
        }

        for (var i = 0; i < placement.Discounts.Count; i++)
        {
            order._discounts.Add(new OrderDiscount(order.Id, i, placement.Discounts[i]));
        }

        order._history.Add(new OrderStatusHistoryEntry(order.Id, null, OrderStatus.Pending, OrderActorType.Customer, placement.CustomerId, null, placement.PlacedAt));
        return order;
    }

    /// <summary>Trimmed; empty → <c>null</c>.</summary>
    public static string? NormalizeNotes(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

    /// <summary>An admin forward step (06 §3.3). The current status again → <c>false</c> (no-op).</summary>
    public Result<bool> ChangeStatusByAdmin(OrderStatus to, Guid adminId, string? reason, DateTimeOffset now)
    {
        var trimmed = OptionalReason(reason);
        if (to == Status)
        {
            return false;
        }

        if (!OrderStateMachine.IsForwardTarget(to) || !OrderStateMachine.CanTransition(Status, to, OrderActorType.Admin))
        {
            return OrderErrors.InvalidTransition;
        }

        Apply(to, OrderActorType.Admin, adminId, trimmed, now);
        return true;
    }

    /// <summary>The customer cancels (06 §2.5): allowed in <c>Pending</c>/<c>Confirmed</c>; already cancelled → <c>false</c>.</summary>
    public Result<bool> CancelByCustomer(Guid customerId, string reason, DateTimeOffset now)
    {
        var trimmed = RequiredReason(reason);
        if (Status == OrderStatus.Cancelled)
        {
            return false;
        }

        if (!OrderStateMachine.CanCustomerCancel(Status))
        {
            return OrderErrors.CannotCancel;
        }

        Apply(OrderStatus.Cancelled, OrderActorType.Customer, customerId, trimmed, now);
        return true;
    }

    /// <summary>An admin cancels (from <c>Pending</c> … <c>OutForDelivery</c>); already cancelled → <c>false</c>.</summary>
    public Result<bool> CancelByAdmin(Guid adminId, string reason, DateTimeOffset now)
    {
        var trimmed = RequiredReason(reason);
        if (Status == OrderStatus.Cancelled)
        {
            return false;
        }

        if (!OrderStateMachine.CanAdminCancel(Status))
        {
            return OrderErrors.InvalidTransition;
        }

        Apply(OrderStatus.Cancelled, OrderActorType.Admin, adminId, trimmed, now);
        return true;
    }

    /// <summary>An admin records a return (from <c>Delivered</c>); already returned → <c>false</c>.</summary>
    public Result<bool> Return(Guid adminId, string reason, DateTimeOffset now)
    {
        var trimmed = RequiredReason(reason);
        if (Status == OrderStatus.Returned)
        {
            return false;
        }

        if (!OrderStateMachine.CanReturn(Status))
        {
            return OrderErrors.InvalidTransition;
        }

        Apply(OrderStatus.Returned, OrderActorType.Admin, adminId, trimmed, now);
        return true;
    }

    /// <summary>Called after the transitions were written to the outbox.</summary>
    public void ClearTransitions() => _transitions.Clear();

    /// <summary>Quantities per variant over every line, ascending variant id (stock is moved per variant, 05 §3.2).</summary>
    public IReadOnlyList<(Guid VariantId, int Quantity)> AggregatedLines() =>
        _items.GroupBy(i => i.VariantId)
            .OrderBy(g => g.Key)
            .Select(g => (g.Key, g.Sum(i => i.Quantity)))
            .ToList();

    /// <summary>The <c>CustomerAnonymized</c> rewrite of 05 §3.5 (amounts, items and history are kept).</summary>
    public void Anonymize(string tombstonePhone)
    {
        CustomerName = DeletedCustomerName;
        CustomerPhone = tombstonePhone;
        DeliveryAddress = DeliveryAddress.Anonymized();
        Notes = null;
    }

    private void Apply(OrderStatus to, OrderActorType actor, Guid actorId, string? reason, DateTimeOffset now)
    {
        var from = Status;
        Status = to;
        switch (to)
        {
            case OrderStatus.Confirmed:
                ConfirmedAt = now;
                break;
            case OrderStatus.Delivered:
                DeliveredAt = now;
                break;
            case OrderStatus.Cancelled:
                CancelledAt = now;
                CancellationReason = reason;
                break;
            case OrderStatus.Returned:
                ReturnedAt = now;
                break;
        }

        UpdatedAt = now;
        _history.Add(new OrderStatusHistoryEntry(Id, from, to, actor, actorId, reason, now));
        _transitions.Add(new OrderTransition(from, to, actor, now));
    }

    private static string RequiredReason(string? reason) =>
        OptionalReason(reason) ?? throw new ArgumentException("A reason is required.", nameof(reason));

    private static string? OptionalReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            return null;
        }

        var trimmed = reason.Trim();
        return trimmed.Length <= MaxReasonLength
            ? trimmed
            : throw new ArgumentException($"A reason has at most {MaxReasonLength} characters.", nameof(reason));
    }

    private static void Validate(OrderPlacement p)
    {
        Require(!string.IsNullOrWhiteSpace(p.OrderNumber) && p.OrderNumber.StartsWith(Ordering.OrderNumber.Prefix, StringComparison.Ordinal), "order number");
        Require(!string.IsNullOrWhiteSpace(p.CustomerName), "customer name");
        Require(!string.IsNullOrWhiteSpace(p.CustomerPhone), "customer phone");
        Require(!string.IsNullOrWhiteSpace(p.IdempotencyKey), "idempotency key");
        ArgumentNullException.ThrowIfNull(p.DeliveryAddress);
        ArgumentNullException.ThrowIfNull(p.Lines);
        ArgumentNullException.ThrowIfNull(p.Discounts);
        Require(p.Lines.Count > 0, "at least one line");
        Require(NormalizeNotes(p.Notes) is not { Length: > MaxNotesLength }, "notes ≤ 300");
        Require(p.Lines.Select(l => l.Position).Distinct().Count() == p.Lines.Count, "distinct positions");

        foreach (var line in p.Lines)
        {
            Require(!string.IsNullOrWhiteSpace(line.Sku) && !string.IsNullOrWhiteSpace(line.ProductName) && !string.IsNullOrWhiteSpace(line.VariantName), "line snapshots");
            Require(line.Quantity is >= MinQuantity and <= MaxQuantity, "quantity 1–999");
            Require(line.UnitPrice > 0 && line.UnitSalePrice is null or > 0, "unit prices > 0");
            Require(line.LineSubtotal == (line.UnitSalePrice ?? line.UnitPrice) * line.Quantity, "line subtotal");
            Require(line.LineDiscount >= 0 && line.LineDiscount <= line.LineSubtotal, "0 ≤ line discount ≤ line subtotal");
        }

        Require(p.Discounts.All(d => d.Amount > 0 && !string.IsNullOrWhiteSpace(d.Label)), "discount amount > 0");
        Require(p.Subtotal >= 0 && p.DiscountTotal >= 0 && p.CreditApplied >= 0 && p.DeliveryFee >= 0 && p.Total >= 0, "amounts ≥ 0");
        Require(p.Lines.Sum(l => l.LineSubtotal) == p.Subtotal, "Σ line subtotal = subtotal");
        Require(p.Lines.Sum(l => l.LineDiscount) == p.DiscountTotal, "Σ line discount = discount total");
        Require(p.Discounts.Where(d => d.Source != OrderDiscountSource.RewardCredit).Sum(d => d.Amount) == p.DiscountTotal, "Σ discounts = discount total");
        Require(p.Discounts.Where(d => d.Source == OrderDiscountSource.RewardCredit).Sum(d => d.Amount) == p.CreditApplied, "Σ credit = credit applied");
        Require(p.Total == p.Subtotal - p.DiscountTotal - p.CreditApplied + p.DeliveryFee, "total equation");
    }

    private static void Require(bool condition, string rule)
    {
        if (!condition)
        {
            throw new ArgumentException($"Inconsistent order placement: {rule}.");
        }
    }
}

/// <summary>An order line (<c>ordering.order_items</c>): snapshots of the variant at placement.</summary>
public sealed class OrderItem : Entity
{
    private OrderItem()
    {
    }

    internal OrderItem(Guid orderId, OrderLineData line, Guid addedByCustomerId)
    {
        OrderId = orderId;
        Position = line.Position;
        VariantId = line.VariantId;
        ProductId = line.ProductId;
        ProductName = line.ProductName;
        VariantName = line.VariantName;
        Sku = line.Sku;
        ImageId = line.ImageId;
        UnitPrice = line.UnitPrice;
        UnitSalePrice = line.UnitSalePrice;
        Quantity = line.Quantity;
        LineSubtotal = line.LineSubtotal;
        LineDiscount = line.LineDiscount;
        AddedByCustomerId = addedByCustomerId;
    }

    public Guid OrderId { get; private set; }

    public int Position { get; private set; }

    public Guid VariantId { get; private set; }

    public Guid ProductId { get; private set; }

    public string ProductName { get; private set; } = string.Empty;

    public string VariantName { get; private set; } = string.Empty;

    public string Sku { get; private set; } = string.Empty;

    public Guid? ImageId { get; private set; }

    public long UnitPrice { get; private set; }

    public long? UnitSalePrice { get; private set; }

    public int Quantity { get; private set; }

    public long LineSubtotal { get; private set; }

    public long LineDiscount { get; private set; }

    public Guid AddedByCustomerId { get; private set; }
}

/// <summary>An applied discount (<c>ordering.order_discounts</c>) in application order.</summary>
public sealed class OrderDiscount : Entity
{
    private OrderDiscount()
    {
    }

    internal OrderDiscount(Guid orderId, int position, OrderDiscountData data)
    {
        OrderId = orderId;
        Position = position;
        Source = data.Source;
        SourceId = data.SourceId;
        Label = data.Label;
        Amount = data.Amount;
    }

    public Guid OrderId { get; private set; }

    public int Position { get; private set; }

    public OrderDiscountSource Source { get; private set; }

    public Guid? SourceId { get; private set; }

    public string Label { get; private set; } = string.Empty;

    public long Amount { get; private set; }
}

/// <summary>One status change (<c>ordering.order_status_history</c>, the order's audit trail, ORD-09).</summary>
public sealed class OrderStatusHistoryEntry : Entity
{
    private OrderStatusHistoryEntry()
    {
    }

    internal OrderStatusHistoryEntry(
        Guid orderId,
        OrderStatus? fromStatus,
        OrderStatus toStatus,
        OrderActorType actorType,
        Guid? actorId,
        string? reason,
        DateTimeOffset createdAt)
    {
        OrderId = orderId;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        ActorType = actorType;
        ActorId = actorId;
        Reason = reason;
        CreatedAt = createdAt;
    }

    public Guid OrderId { get; private set; }

    public OrderStatus? FromStatus { get; private set; }

    public OrderStatus ToStatus { get; private set; }

    public OrderActorType ActorType { get; private set; }

    public Guid? ActorId { get; private set; }

    public string? Reason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
