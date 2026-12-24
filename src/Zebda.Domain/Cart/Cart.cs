using Zebda.Domain.Common;

namespace Zebda.Domain.Cart;

/// <summary>
/// A customer's server-side cart (<c>cart.carts</c>, 05 §3.3). It stores variant ids and quantities only — no prices
/// and no stock. Availability, stock and per-order checks need the Catalog snapshot and live in the Application layer.
/// </summary>
public sealed class Cart : Entity
{
    public const int MaxLines = 50;
    public const int MinQuantity = 1;
    public const int MaxQuantity = 999;

    private readonly List<CartItem> _items = [];

    private Cart()
    {
    }

    public Guid CustomerId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Lines in cart order (<c>added_at</c>, then variant id).</summary>
    public IReadOnlyList<CartItem> Items => _items.OrderBy(i => i.AddedAt).ThenBy(i => i.VariantId).ToList();

    public static Cart Create(Guid customerId, DateTimeOffset now) =>
        new() { CustomerId = customerId, CreatedAt = now, UpdatedAt = now };

    public CartItem? Find(Guid variantId) => _items.FirstOrDefault(i => i.VariantId == variantId);

    /// <summary>
    /// Adds the line or sets its quantity (1–999, else <c>errors.quantity</c>). A <b>new</b> line when the cart already
    /// has <see cref="MaxLines"/> lines → <c>cart.line_limit_reached</c>; existing lines can always change.
    /// </summary>
    public Result SetQuantity(Guid variantId, int quantity, DateTimeOffset now)
    {
        if (quantity is < MinQuantity or > MaxQuantity)
        {
            return CartErrors.QuantityOutOfRange;
        }

        var item = Find(variantId);
        if (item is null)
        {
            if (_items.Count >= MaxLines)
            {
                return CartErrors.LineLimitReached;
            }

            _items.Add(new CartItem(Id, variantId, quantity, now, now));
            UpdatedAt = now;
        }
        else if (item.Quantity != quantity)
        {
            item.SetQuantity(quantity, now);
            UpdatedAt = now;
        }

        return Result.Success();
    }

    /// <summary>
    /// Adds a line that was in the cart before (a closed group order gives it back): quantities are added up to
    /// <see cref="MaxQuantity"/>, a new line keeps <paramref name="addedAt"/>. <see cref="MaxLines"/> does not apply, so nothing is lost.
    /// </summary>
    public void Merge(Guid variantId, int quantity, DateTimeOffset addedAt, DateTimeOffset now)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, MinQuantity);

        var item = Find(variantId);
        var merged = Math.Min(MaxQuantity, (item?.Quantity ?? 0) + quantity);
        if (item is null)
        {
            _items.Add(new CartItem(Id, variantId, merged, addedAt, now));
        }
        else if (item.Quantity == merged)
        {
            return;
        }
        else
        {
            item.SetQuantity(merged, now);
        }

        UpdatedAt = now;
    }

    /// <returns><c>true</c> when the line existed.</returns>
    public bool Remove(Guid variantId, DateTimeOffset now)
    {
        var item = Find(variantId);
        if (item is null)
        {
            return false;
        }

        _items.Remove(item);
        UpdatedAt = now;
        return true;
    }

    /// <returns><c>true</c> when there was at least one line.</returns>
    public bool Clear(DateTimeOffset now)
    {
        if (_items.Count == 0)
        {
            return false;
        }

        _items.Clear();
        UpdatedAt = now;
        return true;
    }
}

/// <summary>A cart line (<c>cart.cart_items</c>, PK cart id + variant id).</summary>
public sealed class CartItem
{
    internal CartItem(Guid cartId, Guid variantId, int quantity, DateTimeOffset addedAt, DateTimeOffset now)
    {
        CartId = cartId;
        VariantId = variantId;
        Quantity = quantity;
        AddedAt = addedAt;
        UpdatedAt = now;
    }

    private CartItem()
    {
    }

    public Guid CartId { get; private set; }

    public Guid VariantId { get; private set; }

    public int Quantity { get; private set; }

    public DateTimeOffset AddedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    internal void SetQuantity(int quantity, DateTimeOffset now)
    {
        Quantity = quantity;
        UpdatedAt = now;
    }
}
