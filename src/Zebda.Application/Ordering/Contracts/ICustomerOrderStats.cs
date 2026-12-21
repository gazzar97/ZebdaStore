namespace Zebda.Application.Ordering.Contracts;

/// <summary>
/// Order figures of one customer as payer (06 §3.4): <see cref="OrdersCount"/> over any status,
/// <see cref="DeliveredOrdersCount"/> and <see cref="DeliveredTotal"/> (Σ <c>total</c>, piastres) over <c>Delivered</c>
/// orders, <see cref="LastOrderAt"/> = latest <c>placedAt</c> (UTC).
/// </summary>
public sealed record CustomerOrderStats(int OrdersCount, int DeliveredOrdersCount, long DeliveredTotal, DateTimeOffset? LastOrderAt)
{
    /// <summary>A customer without orders.</summary>
    public static CustomerOrderStats None { get; } = new(0, 0, 0, null);
}

/// <summary>Order statistics for the customers admin (A07, P4 Part B design note 4).</summary>
public interface ICustomerOrderStats
{
    /// <summary>One grouped query for the whole set; customers without orders are absent from the result.</summary>
    Task<IReadOnlyDictionary<Guid, CustomerOrderStats>> GetAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken);
}
