namespace Zebda.Application.Ordering.Contracts;

/// <summary>Order facts other modules may ask about (promo codes for new customers, 05 §3.4; group orders, 08 §4.1).</summary>
public interface ICustomerOrderHistory
{
    /// <summary><c>true</c> when the customer has an order as payer in any status except <c>Cancelled</c>.</summary>
    Task<bool> HasNonCancelledOrderAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>Those of the customers who ever paid for a delivered order (<c>delivered_at</c> is set), also when it was returned later.</summary>
    Task<IReadOnlySet<Guid>> GetCustomersWithDeliveredOrderAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken);
}
