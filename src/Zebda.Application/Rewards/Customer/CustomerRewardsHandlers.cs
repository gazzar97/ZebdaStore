using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Application.Rewards.Contracts;
using Zebda.Domain.Rewards;

namespace Zebda.Application.Rewards.Customer;

internal sealed class GetMyRewardsHandler(IRewardCreditReader credit, IRewardQueries rewards, TimeProvider timeProvider)
    : IQueryHandler<GetMyRewardsQuery, MyRewardsResponse>
{
    public static readonly TimeSpan ExpiringSoonWindow = TimeSpan.FromDays(14);

    public const int MaxExpiringSoon = 5;

    public async Task<MyRewardsResponse> HandleAsync(GetMyRewardsQuery query, CancellationToken cancellationToken)
    {
        var balance = await credit.GetBalanceAsync(query.CustomerId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var expiring = await rewards.GetExpiringAsync(query.CustomerId, now, now + ExpiringSoonWindow, MaxExpiringSoon, cancellationToken);
        return new MyRewardsResponse(
            balance.Available,
            balance.Pending,
            expiring.Select(e => new ExpiringCredit(e.Amount, e.ExpiresAt.UtcDateTime)).ToList());
    }
}

internal sealed class ListMyRewardLedgerHandler(IRewardQueries rewards, IOrderReferences orders)
    : IQueryHandler<ListMyRewardLedgerQuery, PagedResponse<RewardLedgerItem>>
{
    public async Task<PagedResponse<RewardLedgerItem>> HandleAsync(ListMyRewardLedgerQuery query, CancellationToken cancellationToken)
    {
        var (rows, totalCount) = await rewards.GetLedgerPageAsync(query.CustomerId, query.Page, query.PageSize, cancellationToken);
        var orderIds = rows.Where(IsOrderRow).Select(r => r.SourceId).Distinct().ToList();
        var references = orderIds.Count == 0
            ? new Dictionary<Guid, OrderReference>()
            : await orders.GetAsync(orderIds, cancellationToken);

        var items = rows
            .Select(r => new RewardLedgerItem(
                r.Id,
                r.Type,
                r.State,
                r.Amount,
                RewardLedgerLabels.For(r.Type, r.State),
                IsOrderRow(r) ? references.GetValueOrDefault(r.SourceId)?.OrderNumber : null,
                r.ExpiresAt?.UtcDateTime,
                r.CreatedAt.UtcDateTime))
            .ToList();
        return new PagedResponse<RewardLedgerItem>(items, query.Page, query.PageSize, totalCount);
    }

    private static bool IsOrderRow(RewardLedgerRow row) => row.Type is RewardEntryType.Spent or RewardEntryType.SpendReversed;
}
