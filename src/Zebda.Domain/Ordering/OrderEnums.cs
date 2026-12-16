namespace Zebda.Domain.Ordering;

/// <summary>Stored as text (<c>orders.status</c>, history <c>from_status</c>/<c>to_status</c>); 05 §6.</summary>
public enum OrderStatus
{
    Pending,
    Confirmed,
    Preparing,
    OutForDelivery,
    Delivered,
    Cancelled,
    Returned,
}

/// <summary>Who changed an order's status (<c>order_status_history.actor_type</c>).</summary>
public enum OrderActorType
{
    Customer,
    Admin,
    System,
}

/// <summary>Source of an order discount (<c>order_discounts.source</c>); <c>GroupReward</c>/<c>RewardCredit</c> are used from P5.</summary>
public enum OrderDiscountSource
{
    Promotion,
    PromoCode,
    GroupReward,
    RewardCredit,
}
