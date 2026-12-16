using Microsoft.EntityFrameworkCore;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Ordering;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Ordering;

/// <summary>Real <see cref="ICustomerOrderHistory"/> (replaces the P3 stub): any order as payer except <c>Cancelled</c>.</summary>
internal sealed class CustomerOrderHistory(ZebdaDbContext dbContext) : ICustomerOrderHistory
{
    public Task<bool> HasNonCancelledOrderAsync(Guid customerId, CancellationToken cancellationToken) =>
        dbContext.Orders.AnyAsync(o => o.CustomerId == customerId && o.Status != OrderStatus.Cancelled, cancellationToken);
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
