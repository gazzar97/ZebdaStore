using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zebda.Application.Cart;
using Zebda.Infrastructure.Persistence;
using CustomerCart = Zebda.Domain.Cart.Cart;

namespace Zebda.Infrastructure.Cart.Persistence;

/// <summary>Carts with a row lock for writes (05 §3.3) so parallel adds cannot pass the 50-line limit.</summary>
internal sealed class CartRepository(ZebdaDbContext dbContext) : ICartRepository
{
    private const string InsertSql =
        """
        INSERT INTO cart.carts (id, customer_id, created_at, updated_at)
        VALUES (@id, @customer_id, @now, @now)
        ON CONFLICT (customer_id) DO NOTHING
        """;

    private const string LockSql = "SELECT id FROM cart.carts WHERE customer_id = @customer_id FOR UPDATE";

    public async Task CreateIfMissingAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        RequireTransaction();
        await RawSql.ExecuteAsync(
            dbContext,
            InsertSql,
            [new NpgsqlParameter("id", Guid.CreateVersion7()), new NpgsqlParameter("customer_id", customerId), new NpgsqlParameter("now", now)],
            cancellationToken);
    }

    public async Task<CustomerCart?> GetForUpdateAsync(Guid customerId, CancellationToken cancellationToken)
    {
        RequireTransaction();
        var locked = await RawSql.QueryAsync(dbContext, LockSql, [new NpgsqlParameter("customer_id", customerId)], r => r.GetGuid(0), cancellationToken);
        if (locked.Count == 0)
        {
            return null;
        }

        // Read after the lock, so the items include every line committed by the previous holder.
        return await dbContext.Carts.Include(c => c.Items).SingleAsync(c => c.Id == locked[0], cancellationToken);
    }

    public async Task<IReadOnlyList<CartLineRow>> GetItemsAsync(Guid customerId, CancellationToken cancellationToken) =>
        await (from item in dbContext.CartItems.AsNoTracking()
               join cart in dbContext.Carts on item.CartId equals cart.Id
               where cart.CustomerId == customerId
               orderby item.AddedAt, item.VariantId
               select new CartLineRow(item.VariantId, item.Quantity, item.AddedAt))
            .ToListAsync(cancellationToken);

    private void RequireTransaction()
    {
        if (dbContext.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Cart writes must run inside a transaction (row lock).");
        }
    }
}
