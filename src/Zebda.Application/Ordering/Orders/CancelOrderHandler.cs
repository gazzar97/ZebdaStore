using Zebda.Application.Abstractions;
using Zebda.Application.Ordering.Abstractions;
using Zebda.Domain.Common;
using Zebda.Domain.Ordering;

namespace Zebda.Application.Ordering.Orders;

/// <summary>
/// <c>POST /orders/{id}/cancel</c> (06 §2.5): locks the order row; another customer's or an unknown order → 404;
/// <c>Pending</c>/<c>Confirmed</c> → <c>Cancelled</c> with a history row and the events <c>OrderStatusChanged</c> +
/// <c>OrderCancelled</c>; already cancelled → no-op; later statuses → <c>order.cannot_cancel</c>.
/// </summary>
internal sealed class CancelOrderHandler(IUnitOfWork unitOfWork, IOrderRepository orders, IOutbox outbox, TimeProvider timeProvider)
    : ICommandHandler<CancelOrderCommand, Result>
{
    public async Task<Result> HandleAsync(CancelOrderCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var order = await orders.GetForUpdateAsync(command.OrderId, cancellationToken);
        if (order is null || order.CustomerId != command.CustomerId)
        {
            return OrderErrors.NotFound;
        }

        var changed = order.CancelByCustomer(command.CustomerId, command.Request.Reason!, timeProvider.GetUtcNow());
        return await OrderTransitionSave.SaveAsync(unitOfWork, transaction, outbox, order, changed, cancellationToken);
    }
}

/// <summary>Writes the transition's events and commits; a no-op or a failure writes nothing.</summary>
internal static class OrderTransitionSave
{
    public static async Task<Result> SaveAsync(
        IUnitOfWork unitOfWork,
        IUnitOfWorkTransaction transaction,
        IOutbox outbox,
        Order order,
        Result<bool> changed,
        CancellationToken cancellationToken)
    {
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        if (!changed.Value)
        {
            return Result.Success();
        }

        OrderEvents.Publish(outbox, order);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Result.Success();
    }
}
