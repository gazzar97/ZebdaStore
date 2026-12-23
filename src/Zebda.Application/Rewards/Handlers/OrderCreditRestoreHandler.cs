using Zebda.Application.Abstractions;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Rewards.Contracts;

namespace Zebda.Application.Rewards.Handlers;

/// <summary>
/// A cancelled or returned order gives back the credit it spent, usable for at least 7 days (D-064), in its own transaction.
/// Orders without credit and repeated events change nothing (<see cref="IRewardLedger.RestoreSpendAsync"/>).
/// </summary>
internal sealed class OrderCreditRestoreHandler(IUnitOfWork unitOfWork, IRewardLedger ledger)
    : IDomainEventHandler<OrderCancelled>, IDomainEventHandler<OrderReturned>
{
    public Task HandleAsync(OrderCancelled domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return RestoreAsync(domainEvent.CustomerId, domainEvent.OrderId, cancellationToken);
    }

    public Task HandleAsync(OrderReturned domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return RestoreAsync(domainEvent.CustomerId, domainEvent.OrderId, cancellationToken);
    }

    private async Task RestoreAsync(Guid customerId, Guid orderId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await ledger.RestoreSpendAsync(customerId, orderId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
