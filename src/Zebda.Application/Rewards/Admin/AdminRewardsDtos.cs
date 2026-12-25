using Zebda.Application.Common.Paging;
using Zebda.Domain.Rewards;

namespace Zebda.Application.Rewards.Admin;

/// <summary>Limits of an adjustment (06 §3.4).</summary>
public static class RewardAdjustmentLimits
{
    /// <summary>Largest addition or deduction in piastres: 1,000 EGP (D-078). Larger corrections are made in several steps.</summary>
    public const long MaxAmount = 100_000;

    public const int MinReasonLength = 3;

    public const int MaxReasonLength = 200;
}

/// <summary><c>POST /admin/customers/{id}/rewards/adjustments</c>: signed piastres and the reason for staff.</summary>
public sealed record AdjustRewardsRequest(long Amount, string? Reason);

/// <param name="IdempotencyKey">Also stored in the ledger, so an adjustment is applied once even without the middleware's row.</param>
public sealed record AdjustRewardsCommand(Guid CustomerId, Guid IdempotencyKey, AdjustRewardsRequest Request);

public sealed record GetCustomerRewardLedgerQuery(Guid CustomerId, int Page = 1, int PageSize = Paging.DefaultPageSize);

/// <summary><c>GET /admin/customers/{id}/rewards/ledger</c> (06 §3.4), in piastres.</summary>
/// <param name="Available">What the customer can spend now, or the debt as a negative amount.</param>
/// <param name="Pending">Credit waiting for the delivery of an order.</param>
/// <param name="DefaultExpiryDays">After how many days credit added now expires.</param>
/// <param name="Entries">Every row, newest first.</param>
public sealed record AdminCustomerRewardsResponse(
    long Available,
    long Pending,
    int DefaultExpiryDays,
    PagedResponse<AdminRewardLedgerItem> Entries);

/// <summary>A ledger row as staff see it.</summary>
/// <param name="Amount">Signed piastres.</param>
/// <param name="Remaining">The unspent part; only for credit that can be spent.</param>
/// <param name="Label">Arabic, ready to show.</param>
/// <param name="Reason">Only for <c>Adjustment</c>; never shown to the customer.</param>
/// <param name="OrderId">Only for <c>Spent</c> and <c>SpendReversed</c>.</param>
/// <param name="AdminFullName">Only for <c>Adjustment</c>; <c>null</c> when the admin no longer exists.</param>
/// <param name="ExpiresAt">Only for credit that can be spent.</param>
public sealed record AdminRewardLedgerItem(
    Guid Id,
    RewardEntryType Type,
    RewardEntryState State,
    long Amount,
    long? Remaining,
    string Label,
    string? Reason,
    Guid? OrderId,
    string? OrderNumber,
    string? AdminFullName,
    DateTime? ExpiresAt,
    DateTime CreatedAt);
