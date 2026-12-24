using Zebda.Application.Cart.Contracts;

namespace Zebda.Application.Cart;

internal sealed class CartTransfer(ICartRepository carts, TimeProvider timeProvider) : ICartTransfer
{
    public async Task<IReadOnlyList<CartTransferLine>> TakeAllAsync(Guid customerId, CancellationToken cancellationToken)
    {
        if (await carts.GetForUpdateAsync(customerId, cancellationToken) is not { } cart)
        {
            return [];
        }

        var lines = cart.Items.Select(i => new CartTransferLine(i.VariantId, i.Quantity, i.AddedAt)).ToList();
        cart.Clear(timeProvider.GetUtcNow());
        return lines;
    }

    public async Task PutBackAsync(Guid customerId, IReadOnlyList<CartTransferLine> lines, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (lines.Count == 0)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        await carts.CreateIfMissingAsync(customerId, now, cancellationToken);
        var cart = await carts.GetForUpdateAsync(customerId, cancellationToken)
            ?? throw new InvalidOperationException("The cart row must exist after CreateIfMissingAsync.");
        foreach (var line in lines)
        {
            cart.Merge(line.VariantId, line.Quantity, line.AddedAt, now);
        }
    }
}
