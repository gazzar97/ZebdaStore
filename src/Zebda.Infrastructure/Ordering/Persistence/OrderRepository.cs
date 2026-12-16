using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zebda.Application.Ordering.Abstractions;
using Zebda.Domain.Ordering;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Ordering.Persistence;

internal sealed class OrderRepository(ZebdaDbContext dbContext) : IOrderRepository
{
    private const string AnonymizeSql =
        """
        UPDATE ordering.orders
        SET customer_name = @name,
            customer_phone = @phone,
            delivery_address = jsonb_build_object('governorate', delivery_address->'governorate', 'cityArea', delivery_address->'cityArea'),
            notes = NULL
        WHERE customer_id = @customer_id
        """;

    public void Add(Order order) => dbContext.Orders.Add(order);

    public async Task<Order?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Order transitions lock the order row inside a transaction.");
        }

        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM ordering.orders WHERE id = {id} FOR UPDATE", cancellationToken);
        return await dbContext.Orders
            .Include(o => o.Items)
            .Include(o => o.History)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
    }

    public Task<bool> HasOpenOrderAsync(Guid customerId, CancellationToken cancellationToken) =>
        dbContext.Orders.AnyAsync(
            o => o.CustomerId == customerId
                && (o.Status == OrderStatus.Pending || o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Preparing || o.Status == OrderStatus.OutForDelivery),
            cancellationToken);

    public Task<bool> ExistsForKeyAsync(Guid customerId, string idempotencyKey, CancellationToken cancellationToken) =>
        dbContext.Orders.AnyAsync(o => o.CustomerId == customerId && o.IdempotencyKey == idempotencyKey, cancellationToken);

    public Task<int> AnonymizeCustomerAsync(Guid customerId, string customerName, string tombstonePhone, CancellationToken cancellationToken) =>
        RawSql.ExecuteAsync(
            dbContext,
            AnonymizeSql,
            [new NpgsqlParameter("name", customerName), new NpgsqlParameter("phone", tombstonePhone), new NpgsqlParameter("customer_id", customerId)],
            cancellationToken);
}

/// <summary><c>ZB-</c> + <c>nextval('ordering.order_number_seq')</c>; gaps from rolled-back checkouts are normal (D-050).</summary>
internal sealed class OrderNumberGenerator(ZebdaDbContext dbContext) : IOrderNumberGenerator
{
    public const string SequenceName = "order_number_seq";

    public async Task<string> NextAsync(CancellationToken cancellationToken)
    {
        var value = await RawSql.QueryAsync(dbContext, $"SELECT nextval('{Schemas.Ordering}.{SequenceName}')", [], r => r.GetInt64(0), cancellationToken);
        return OrderNumber.Format(value[0]);
    }
}
