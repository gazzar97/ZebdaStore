using Zebda.Application.Common.Paging;
using Zebda.Domain.Rewards;

namespace Zebda.Application.Rewards.Customer;

public sealed record GetMyRewardsQuery(Guid CustomerId);

/// <summary><c>GET /me/rewards</c> (06 §2.2), in piastres.</summary>
/// <param name="Available">What can be spent now; 0 for a customer in debt.</param>
/// <param name="Pending">Credit waiting for the delivery of an order.</param>
/// <param name="ExpiringSoon">Unspent credit that expires within 14 days, summed per expiry, earliest first, at most 5.</param>
public sealed record MyRewardsResponse(long Available, long Pending, IReadOnlyList<ExpiringCredit> ExpiringSoon);

public sealed record ExpiringCredit(long Amount, DateTime ExpiresAt);

public sealed record ListMyRewardLedgerQuery(Guid CustomerId, int Page = 1, int PageSize = Paging.DefaultPageSize);

/// <summary>An item of <c>GET /me/rewards/ledger</c> (06 §2.2).</summary>
/// <param name="Amount">Signed piastres.</param>
/// <param name="Label">Arabic, ready to show.</param>
/// <param name="OrderNumber">Only for <c>Spent</c> and <c>SpendReversed</c>.</param>
/// <param name="ExpiresAt">Only for credit that can be spent.</param>
public sealed record RewardLedgerItem(
    Guid Id,
    RewardEntryType Type,
    RewardEntryState State,
    long Amount,
    string Label,
    string? OrderNumber,
    DateTime? ExpiresAt,
    DateTime CreatedAt);
