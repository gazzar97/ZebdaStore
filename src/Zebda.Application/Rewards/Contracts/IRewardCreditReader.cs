namespace Zebda.Application.Rewards.Contracts;

/// <summary>The customer's available reward credit (piastres).</summary>
public interface IRewardCreditReader
{
    Task<long> GetAvailableAsync(Guid customerId, CancellationToken cancellationToken);
}
