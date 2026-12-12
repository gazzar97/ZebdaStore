using Microsoft.Extensions.Logging;
using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Contracts;
using Zebda.Application.Pricing.Contracts;
using Zebda.Domain.Cart;
using Zebda.Domain.Common;

namespace Zebda.Application.Cart;

/// <summary>
/// <c>PUT /cart/items/{variantId}</c> (06 §2.4): unknown variant → 404; the cart row is created if missing and locked,
/// then — only when the request adds the line or increases it — availability, <c>maxPerOrder</c>, stock and the
/// 50-line limit are checked. Lowering or keeping a quantity always succeeds.
/// </summary>
internal sealed class SetCartItemHandler(
    IUnitOfWork unitOfWork,
    ICartRepository carts,
    ICatalogVariantReader catalog,
    TimeProvider timeProvider) : ICommandHandler<SetCartItemCommand, Result>
{
    public async Task<Result> HandleAsync(SetCartItemCommand command, CancellationToken cancellationToken)
    {
        if (command.Quantity is < Domain.Cart.Cart.MinQuantity or > Domain.Cart.Cart.MaxQuantity)
        {
            return CartErrors.QuantityOutOfRange;
        }

        var now = timeProvider.GetUtcNow();
        var snapshot = (await catalog.GetSnapshotsAsync([command.VariantId], now, cancellationToken)).FirstOrDefault();
        if (snapshot is null)
        {
            return CartErrors.NotFound;
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await carts.CreateIfMissingAsync(command.CustomerId, now, cancellationToken);
        var cart = await carts.GetForUpdateAsync(command.CustomerId, cancellationToken)
            ?? throw new InvalidOperationException("The cart row must exist after CreateIfMissingAsync.");

        var current = cart.Find(command.VariantId)?.Quantity;
        if (current is null || command.Quantity > current)
        {
            var increase = CheckIncrease(command.Quantity, snapshot);
            if (increase is not null)
            {
                return increase;
            }
        }

        var set = cart.SetQuantity(command.VariantId, command.Quantity, now);
        if (set.IsFailure)
        {
            return set;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }

    /// <summary>The checks of an added or increased line, in 06 §2.4 order; <c>null</c> when allowed.</summary>
    internal static Error? CheckIncrease(int quantity, CatalogVariantSnapshot snapshot)
    {
        if (!snapshot.IsOrderable)
        {
            return CartErrors.ItemUnavailable;
        }

        if (snapshot.MaxPerOrder is { } max && quantity > max)
        {
            return CartErrors.MaxPerOrderExceeded;
        }

        return quantity > snapshot.StockQty ? CartErrors.ItemOutOfStock : null;
    }
}

/// <summary><c>DELETE /cart/items/{variantId}</c>: idempotent.</summary>
internal sealed class RemoveCartItemHandler(IUnitOfWork unitOfWork, ICartRepository carts, TimeProvider timeProvider)
    : ICommandHandler<RemoveCartItemCommand, Result>
{
    public async Task<Result> HandleAsync(RemoveCartItemCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var cart = await carts.GetForUpdateAsync(command.CustomerId, cancellationToken);
        if (cart is not null && cart.Remove(command.VariantId, timeProvider.GetUtcNow()))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Result.Success();
    }
}

/// <summary><c>DELETE /cart</c>: idempotent.</summary>
internal sealed class ClearCartHandler(IUnitOfWork unitOfWork, ICartRepository carts, TimeProvider timeProvider)
    : ICommandHandler<ClearCartCommand, Result>
{
    public async Task<Result> HandleAsync(ClearCartCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var cart = await carts.GetForUpdateAsync(command.CustomerId, cancellationToken);
        if (cart is not null && cart.Clear(timeProvider.GetUtcNow()))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Result.Success();
    }
}

/// <summary>
/// <c>GET /cart</c> and <c>POST /cart/quote</c>: cart lines (cart order) → Catalog snapshots (unknown ids skipped with
/// a warning) → availability/issue per line → the Pricing quote. A missing or empty cart gives the empty quote.
/// </summary>
internal sealed partial class QuoteCartHandler(
    ICartRepository carts,
    ICatalogVariantReader catalog,
    ICartQuoteCalculator calculator,
    TimeProvider timeProvider,
    ILogger<QuoteCartHandler> logger) : IQueryHandler<QuoteCartQuery, Quote>
{
    public async Task<Quote> HandleAsync(QuoteCartQuery query, CancellationToken cancellationToken)
    {
        var items = await carts.GetItemsAsync(query.CustomerId, cancellationToken);
        var snapshots = items.Count == 0
            ? new Dictionary<Guid, CatalogVariantSnapshot>()
            : (await catalog.GetSnapshotsAsync(items.Select(i => i.VariantId).ToList(), timeProvider.GetUtcNow(), cancellationToken))
                .ToDictionary(s => s.VariantId);

        var lines = new List<QuoteLineInput>(items.Count);
        foreach (var item in items)
        {
            if (!snapshots.TryGetValue(item.VariantId, out var snapshot))
            {
                LogUnknownVariant(logger, item.VariantId);
                continue;
            }

            var (availability, issue) = CartLineEvaluator.Evaluate(item.Quantity, snapshot);
            lines.Add(new QuoteLineInput(
                snapshot.VariantId,
                snapshot.ProductId,
                snapshot.ProductName,
                snapshot.VariantName,
                snapshot.ThumbUrl,
                snapshot.CategoryPath,
                snapshot.UnitPrice,
                snapshot.ActiveSalePrice,
                item.Quantity,
                lines.Count,
                snapshot.MaxPerOrder,
                availability,
                issue));
        }

        var promoCode = string.IsNullOrWhiteSpace(query.PromoCode) ? null : query.PromoCode;
        return await calculator.QuoteAsync(new CartQuoteInput(query.CustomerId, lines, promoCode, query.UseCredit), cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cart line skipped: variant {VariantId} is unknown to the catalog")]
    private static partial void LogUnknownVariant(ILogger logger, Guid variantId);
}
