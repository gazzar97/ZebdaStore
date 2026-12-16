using Zebda.Application.Abstractions;
using Zebda.Application.Catalog.Abstractions;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Catalog;

namespace Zebda.Application.Catalog.Handlers;

/// <summary>
/// Puts the stock of a cancelled or returned order back (05 §3.2 "Order movements"): one transaction, variants ascending,
/// one <c>OrderCancelled</c>/<c>OrderReturned</c> movement per variant with <c>reference_id</c> = order id and no admin.
/// A second delivery of the event hits <c>ux_stock_movements_order_variant_reason</c>: the transaction is rolled back and
/// nothing changes (idempotent, also for two outbox processors at once). Never checks the 100 000 000 ceiling.
/// </summary>
internal sealed class OrderStockRestoreHandler(IUnitOfWork unitOfWork, IStockLedger ledger)
    : IDomainEventHandler<OrderCancelled>, IDomainEventHandler<OrderReturned>
{
    public const string OrderMovementConstraint = "ux_stock_movements_order_variant_reason";

    public Task HandleAsync(OrderCancelled domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return RestoreAsync(domainEvent.OrderId, domainEvent.Lines, StockMovementReason.OrderCancelled, cancellationToken);
    }

    public Task HandleAsync(OrderReturned domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return RestoreAsync(domainEvent.OrderId, domainEvent.Lines, StockMovementReason.OrderReturned, cancellationToken);
    }

    private async Task RestoreAsync(Guid orderId, IReadOnlyList<OrderStockLine> lines, StockMovementReason reason, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            foreach (var line in lines.GroupBy(l => l.VariantId).OrderBy(g => g.Key))
            {
                var quantity = line.Sum(l => l.Quantity);
                if (quantity > 0)
                {
                    _ = await ledger.TryApplyAsync(line.Key, quantity, reason, note: null, referenceId: orderId, adminUserId: null, cancellationToken)
                        ?? throw new InvalidOperationException($"Variant {line.Key} of order {orderId} no longer exists; stock not restored.");
                }
            }
        }
        catch (ConstraintViolationException ex) when (ex.ConstraintName == OrderMovementConstraint)
        {
            // Already restored by an earlier (or concurrent) delivery: disposing the transaction rolls this one back.
            return;
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
