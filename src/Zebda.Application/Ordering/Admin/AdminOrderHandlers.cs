using Zebda.Application.Abstractions;
using Zebda.Application.Ordering.Abstractions;
using Zebda.Application.Ordering.Orders;
using Zebda.Domain.Common;
using Zebda.Domain.Ordering;

namespace Zebda.Application.Ordering.Admin;

/// <summary>
/// The admin transitions of 06 §3.3: the order row is locked (<c>SELECT … FOR UPDATE</c>) so two admins are serialised;
/// the current status again → no-op; a transition outside 05 §6 → <c>order.invalid_transition</c>; unknown id → 404.
/// Each change writes a history row (actor <c>Admin</c>) and its outbox events; no audit-log row (D-051).
/// </summary>
internal abstract class AdminOrderTransitionHandler(
    IUnitOfWork unitOfWork,
    IOrderRepository orders,
    IOutbox outbox,
    ICurrentActor actor,
    TimeProvider timeProvider)
{
    protected async Task<Result> ExecuteAsync(Guid orderId, Func<Order, Guid, DateTimeOffset, Result<bool>> change, CancellationToken cancellationToken)
    {
        var adminId = actor.Kind == ActorKind.Admin && actor.Id is { } id
            ? id
            : throw new InvalidOperationException("Admin order transitions need an admin actor.");

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var order = await orders.GetForUpdateAsync(orderId, cancellationToken);
        if (order is null)
        {
            return OrderErrors.NotFound;
        }

        var changed = change(order, adminId, timeProvider.GetUtcNow());
        return await OrderTransitionSave.SaveAsync(unitOfWork, transaction, outbox, order, changed, cancellationToken);
    }
}

/// <summary><c>POST /admin/orders/{id}/status</c>.</summary>
internal sealed class AdminChangeOrderStatusHandler(
    IUnitOfWork unitOfWork,
    IOrderRepository orders,
    IOutbox outbox,
    ICurrentActor actor,
    TimeProvider timeProvider)
    : AdminOrderTransitionHandler(unitOfWork, orders, outbox, actor, timeProvider), ICommandHandler<AdminChangeOrderStatusCommand, Result>
{
    public Task<Result> HandleAsync(AdminChangeOrderStatusCommand command, CancellationToken cancellationToken)
    {
        var target = command.Request.Target ?? throw new InvalidOperationException("The validator guarantees a known toStatus.");
        return ExecuteAsync(command.OrderId, (order, adminId, now) => order.ChangeStatusByAdmin(target, adminId, command.Request.Reason, now), cancellationToken);
    }
}

/// <summary><c>POST /admin/orders/{id}/cancel</c>.</summary>
internal sealed class AdminCancelOrderHandler(
    IUnitOfWork unitOfWork,
    IOrderRepository orders,
    IOutbox outbox,
    ICurrentActor actor,
    TimeProvider timeProvider)
    : AdminOrderTransitionHandler(unitOfWork, orders, outbox, actor, timeProvider), ICommandHandler<AdminCancelOrderCommand, Result>
{
    public Task<Result> HandleAsync(AdminCancelOrderCommand command, CancellationToken cancellationToken) =>
        ExecuteAsync(command.OrderId, (order, adminId, now) => order.CancelByAdmin(adminId, command.Request.Reason!, now), cancellationToken);
}

/// <summary><c>POST /admin/orders/{id}/return</c>.</summary>
internal sealed class AdminReturnOrderHandler(
    IUnitOfWork unitOfWork,
    IOrderRepository orders,
    IOutbox outbox,
    ICurrentActor actor,
    TimeProvider timeProvider)
    : AdminOrderTransitionHandler(unitOfWork, orders, outbox, actor, timeProvider), ICommandHandler<AdminReturnOrderCommand, Result>
{
    public Task<Result> HandleAsync(AdminReturnOrderCommand command, CancellationToken cancellationToken) =>
        ExecuteAsync(command.OrderId, (order, adminId, now) => order.Return(adminId, command.Request.Reason!, now), cancellationToken);
}
