using Microsoft.EntityFrameworkCore;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Ordering;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Ordering;

/// <summary>Real <see cref="ICustomerOrderHistory"/> (replaces the P3 stub): reads the orders themselves.</summary>
internal sealed class CustomerOrderHistory(ZebdaDbContext dbContext) : ICustomerOrderHistory
{
    public Task<bool> HasNonCancelledOrderAsync(Guid customerId, CancellationToken cancellationToken) =>
        dbContext.Orders.AnyAsync(o => o.CustomerId == customerId && o.Status != OrderStatus.Cancelled, cancellationToken);

    public async Task<IReadOnlySet<Guid>> GetCustomersWithDeliveredOrderAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(customerIds);
        if (customerIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var ids = customerIds.Distinct().ToList();
        return await dbContext.Orders
            .Where(o => ids.Contains(o.CustomerId) && o.DeliveredAt != null)
            .Select(o => o.CustomerId)
            .Distinct()
            .ToHashSetAsync(cancellationToken);
    }
}

/// <summary><see cref="IOrderReferences"/>: order number and customer name snapshot per order id.</summary>
internal sealed class OrderReferences(ZebdaDbContext dbContext) : IOrderReferences
{
    public async Task<IReadOnlyDictionary<Guid, OrderReference>> GetAsync(IReadOnlyCollection<Guid> orderIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(orderIds);
        if (orderIds.Count == 0)
        {
            return new Dictionary<Guid, OrderReference>();
        }

        var ids = orderIds.Distinct().ToList();
        return await dbContext.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.Id))
            .Select(o => new OrderReference(o.Id, o.OrderNumber, o.CustomerName))
            .ToDictionaryAsync(r => r.OrderId, cancellationToken);
    }
}

/// <summary><see cref="IOrderStatusReader"/>: the current status of one order.</summary>
internal sealed class OrderStatusReader(ZebdaDbContext dbContext) : IOrderStatusReader
{
    public async Task<OrderStatusKind?> GetAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var status = await dbContext.Orders.AsNoTracking()
            .Where(o => o.Id == orderId)
            .Select(o => (OrderStatus?)o.Status)
            .FirstOrDefaultAsync(cancellationToken);

        // The contract enum has the same members in the same order; a test keeps them equal.
        return (OrderStatusKind?)(int?)status;
    }
}

/// <summary>
/// <see cref="ICustomerOrderStats"/>: one grouped query per call (06 §3.4): count over any status, delivered count and
/// Σ <c>total</c> over <c>Delivered</c>, latest <c>placed_at</c>.
/// </summary>
internal sealed class CustomerOrderStatsReader(ZebdaDbContext dbContext) : ICustomerOrderStats
{
    public async Task<IReadOnlyDictionary<Guid, CustomerOrderStats>> GetAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(customerIds);
        if (customerIds.Count == 0)
        {
            return new Dictionary<Guid, CustomerOrderStats>();
        }

        var ids = customerIds.Distinct().ToList();
        var rows = await dbContext.Orders.AsNoTracking()
            .Where(o => ids.Contains(o.CustomerId))
            .GroupBy(o => o.CustomerId)
            .Select(g => new
            {
                CustomerId = g.Key,
                OrdersCount = g.Count(),
                DeliveredCount = g.Count(o => o.Status == OrderStatus.Delivered),
                DeliveredTotal = g.Where(o => o.Status == OrderStatus.Delivered).Sum(o => (long?)o.Total),
                LastOrderAt = g.Max(o => (DateTimeOffset?)o.PlacedAt),
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            r => r.CustomerId,
            r => new CustomerOrderStats(r.OrdersCount, r.DeliveredCount, r.DeliveredTotal ?? 0, r.LastOrderAt));
    }
}
