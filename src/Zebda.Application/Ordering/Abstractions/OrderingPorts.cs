using Zebda.Domain.Ordering;

namespace Zebda.Application.Ordering.Abstractions;

/// <summary>Database constraint names the ordering handlers map to errors.</summary>
public static class OrderingConstraints
{
    /// <summary><c>UNIQUE (customer_id, idempotency_key)</c>: second guard behind the idempotency middleware (D-047).</summary>
    public const string CustomerIdempotencyKey = "ux_orders_customer_idempotency_key";
}

/// <summary>Persistence of <c>ordering.*</c> (05 §3.5).</summary>
public interface IOrderRepository
{
    void Add(Order order);

    /// <summary>
    /// Locks the order row (<c>SELECT … FOR UPDATE</c>, needs a transaction), then loads it tracked with its items and
    /// history, so concurrent transitions are serialised (05 §4 rule 9).
    /// </summary>
    Task<Order?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Whether the customer has an order as payer in <c>Pending</c>, <c>Confirmed</c>, <c>Preparing</c> or <c>OutForDelivery</c>.</summary>
    Task<bool> HasOpenOrderAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>Whether an order of the customer already carries this <c>Idempotency-Key</c> (indexed by <c>ux_orders_customer_idempotency_key</c>).</summary>
    Task<bool> ExistsForKeyAsync(Guid customerId, string idempotencyKey, CancellationToken cancellationToken);

    /// <summary>
    /// The 05 §3.5 anonymisation rewrite of every order of the customer in one <c>UPDATE … WHERE customer_id = @id</c>:
    /// name, tombstone phone, address reduced to governorate and area, no notes. Idempotent.
    /// </summary>
    Task<int> AnonymizeCustomerAsync(Guid customerId, string customerName, string tombstonePhone, CancellationToken cancellationToken);
}

/// <summary><c>ZB-</c> + <c>nextval('ordering.order_number_seq')</c> (05 §3.5).</summary>
public interface IOrderNumberGenerator
{
    Task<string> NextAsync(CancellationToken cancellationToken);
}
