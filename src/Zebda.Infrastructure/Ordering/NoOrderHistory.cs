using Zebda.Application.Ordering.Contracts;

namespace Zebda.Infrastructure.Ordering;

/// <summary>Until checkout exists nobody has an order, so everyone is a new customer. Replaced in P4.</summary>
internal sealed class NoOrderHistory : ICustomerOrderHistory
{
    // Replaced in P4.
    public Task<bool> HasNonCancelledOrderAsync(Guid customerId, CancellationToken cancellationToken) => Task.FromResult(false);
}
