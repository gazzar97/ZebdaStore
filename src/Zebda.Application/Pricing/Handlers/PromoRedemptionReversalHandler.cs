using Zebda.Application.Abstractions;
using Zebda.Application.Ordering.Contracts;

namespace Zebda.Application.Pricing.Handlers;

/// <summary>
/// A cancelled or returned order gives its promo-code use back (05 §3.4 "Reverse", D-051): the <c>Applied</c> redemption
/// becomes <c>Reversed</c> and <c>times_redeemed</c> − 1, in one transaction. Idempotent (<c>status = 'Applied'</c> guard).
/// </summary>
internal sealed class PromoRedemptionReversalHandler(IUnitOfWork unitOfWork, IPromoRedemptionWriter redemptions)
    : IDomainEventHandler<OrderCancelled>, IDomainEventHandler<OrderReturned>
{
    public Task HandleAsync(OrderCancelled domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return ReverseAsync(domainEvent.OrderId, cancellationToken);
    }

    public Task HandleAsync(OrderReturned domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return ReverseAsync(domainEvent.OrderId, cancellationToken);
    }

    private async Task ReverseAsync(Guid orderId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        if (await redemptions.ReverseForOrderAsync(orderId, cancellationToken) > 0)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
