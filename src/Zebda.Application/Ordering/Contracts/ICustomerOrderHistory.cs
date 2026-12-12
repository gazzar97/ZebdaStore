namespace Zebda.Application.Ordering.Contracts;

/// <summary>Order facts other modules may ask about (promo codes for new customers, 05 §3.4).</summary>
public interface ICustomerOrderHistory
{
    /// <summary><c>true</c> when the customer has an order as payer in any status except <c>Cancelled</c>.</summary>
    Task<bool> HasNonCancelledOrderAsync(Guid customerId, CancellationToken cancellationToken);
}
