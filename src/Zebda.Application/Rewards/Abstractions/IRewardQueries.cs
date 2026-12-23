using Zebda.Domain.Rewards;

namespace Zebda.Application.Rewards.Abstractions;

/// <summary>Reads of a customer's credit history, for the customer and for the admin.</summary>
public interface IRewardQueries
{
    /// <summary>Unspent credit with <paramref name="after"/> &lt; expiry ≤ <paramref name="until"/>, summed per expiry, earliest first.</summary>
    Task<IReadOnlyList<ExpiringCreditRow>> GetExpiringAsync(
        Guid customerId, DateTimeOffset after, DateTimeOffset until, int limit, CancellationToken cancellationToken);

    /// <summary>A page of the customer's rows, newest first, and their total count, both without reversals of 0.</summary>
    Task<(IReadOnlyList<RewardLedgerRow> Rows, int TotalCount)> GetLedgerPageAsync(
        Guid customerId, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>What the customer can spend at <paramref name="now"/>, or the debt as a negative amount, and the pending credit.</summary>
    Task<(long Available, long Pending)> GetAdminBalanceAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>A page of all rows of the customer, newest first, and their total count, both with reversals of 0.</summary>
    Task<(IReadOnlyList<AdminRewardLedgerRow> Rows, int TotalCount)> GetAdminLedgerPageAsync(
        Guid customerId, int page, int pageSize, CancellationToken cancellationToken);
}

public sealed record ExpiringCreditRow(long Amount, DateTimeOffset ExpiresAt);

public sealed record RewardLedgerRow(
    Guid Id,
    RewardEntryType Type,
    RewardEntryState State,
    long Amount,
    Guid SourceId,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt);

public sealed record AdminRewardLedgerRow(
    Guid Id,
    RewardEntryType Type,
    RewardEntryState State,
    long Amount,
    long? Remaining,
    Guid SourceId,
    string? Reason,
    Guid? CreatedByAdminId,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt);
