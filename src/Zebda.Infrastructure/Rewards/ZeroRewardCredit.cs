using Zebda.Application.Rewards.Contracts;

namespace Zebda.Infrastructure.Rewards;

/// <summary>No rewards ledger yet: available credit is always 0. Replaced in P5.</summary>
internal sealed class ZeroRewardCredit : IRewardCreditReader
{
    // Replaced in P5.
    public Task<long> GetAvailableAsync(Guid customerId, CancellationToken cancellationToken) => Task.FromResult(0L);
}
