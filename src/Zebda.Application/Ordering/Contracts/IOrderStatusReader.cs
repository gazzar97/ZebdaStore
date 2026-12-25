namespace Zebda.Application.Ordering.Contracts;

/// <summary>The status of an order for modules that only link to it (the group a customer ordered with, 06 §2.6).</summary>
public interface IOrderStatusReader
{
    /// <returns><c>null</c> = no such order. The caller checks who may know the status.</returns>
    Task<OrderStatusKind?> GetAsync(Guid orderId, CancellationToken cancellationToken);
}
