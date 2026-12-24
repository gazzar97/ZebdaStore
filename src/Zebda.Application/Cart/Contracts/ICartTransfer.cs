namespace Zebda.Application.Cart.Contracts;

public sealed record CartTransferLine(Guid VariantId, int Quantity, DateTimeOffset AddedAt);

/// <summary>Moves lines between the personal cart and a group order. <b>Caller's transaction</b>, saved by the caller; both lock the cart row.</summary>
public interface ICartTransfer
{
    /// <summary>Empties the cart and returns its lines in cart order; empty without a cart.</summary>
    Task<IReadOnlyList<CartTransferLine>> TakeAllAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>
    /// Adds the lines to the cart, which is created when missing. Quantities are added up to the maximum of a line; a new line
    /// keeps its <c>AddedAt</c>, and the cart may then have more lines than a customer can add.
    /// </summary>
    Task PutBackAsync(Guid customerId, IReadOnlyList<CartTransferLine> lines, CancellationToken cancellationToken);
}
