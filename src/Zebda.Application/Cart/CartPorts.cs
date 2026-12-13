using Zebda.Domain.Cart;

namespace Zebda.Application.Cart;

/// <summary>A cart line as read for the quote (no tracking).</summary>
public sealed record CartLineRow(Guid VariantId, int Quantity, DateTimeOffset AddedAt);

/// <summary>Persistence of <c>cart.carts</c> / <c>cart.cart_items</c> (05 §3.3).</summary>
public interface ICartRepository
{
    /// <summary><c>INSERT … ON CONFLICT (customer_id) DO NOTHING</c> (needs an open transaction).</summary>
    Task CreateIfMissingAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// The customer's cart with its items, tracked, after locking the cart row (<c>SELECT … FOR UPDATE</c>); items are
    /// read after the lock so parallel writers see each other's lines. Needs an open transaction.
    /// </summary>
    Task<Domain.Cart.Cart?> GetForUpdateAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>The customer's lines in cart order (<c>added_at</c>, then variant id); empty without a cart.</summary>
    Task<IReadOnlyList<CartLineRow>> GetItemsAsync(Guid customerId, CancellationToken cancellationToken);
}
