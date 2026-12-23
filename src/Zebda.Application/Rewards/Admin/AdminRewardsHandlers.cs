using Zebda.Application.Abstractions;
using Zebda.Application.Common.Paging;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Ordering.Contracts;
using Zebda.Application.Platform.Contracts;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Application.Rewards.Customer;
using Zebda.Domain.Common;
using Zebda.Domain.Rewards;

namespace Zebda.Application.Rewards.Admin;

/// <summary><c>GET /admin/customers/{id}/rewards/ledger</c>: balance, default expiry and a page of all rows.</summary>
internal sealed class GetCustomerRewardLedgerHandler(
    ICustomerDirectory customers,
    IRewardQueries rewards,
    IAppSettings settings,
    IOrderReferences orders,
    IAdminUserDirectory admins,
    TimeProvider timeProvider) : IQueryHandler<GetCustomerRewardLedgerQuery, Result<AdminCustomerRewardsResponse>>
{
    public async Task<Result<AdminCustomerRewardsResponse>> HandleAsync(GetCustomerRewardLedgerQuery query, CancellationToken cancellationToken)
    {
        if (!await customers.ExistsAsync(query.CustomerId, cancellationToken))
        {
            return RewardErrors.CustomerNotFound;
        }

        var (available, pending) = await rewards.GetAdminBalanceAsync(query.CustomerId, timeProvider.GetUtcNow(), cancellationToken);
        var defaults = await settings.GetRewardsAsync(cancellationToken);
        var (rows, totalCount) = await rewards.GetAdminLedgerPageAsync(query.CustomerId, query.Page, query.PageSize, cancellationToken);

        var orderIds = rows.Select(AdminRewardLedgerItems.OrderIdOf).OfType<Guid>().Distinct().ToList();
        var references = orderIds.Count == 0 ? new Dictionary<Guid, OrderReference>() : await orders.GetAsync(orderIds, cancellationToken);
        var adminIds = rows.Select(r => r.CreatedByAdminId).OfType<Guid>().Distinct().ToList();
        var names = adminIds.Count == 0 ? new Dictionary<Guid, AdminUserSummary>() : await admins.GetByIdsAsync(adminIds, cancellationToken);

        var items = rows.Select(r => AdminRewardLedgerItems.From(r, references, names)).ToList();
        return new AdminCustomerRewardsResponse(
            available,
            pending,
            defaults.DefaultExpiryDays,
            new PagedResponse<AdminRewardLedgerItem>(items, query.Page, query.PageSize, totalCount));
    }
}

/// <summary>
/// <c>POST /admin/customers/{id}/rewards/adjustments</c>. The ledger row, the balance and the audit row are saved together. A
/// request that was already applied gives the same row again.
/// </summary>
internal sealed class AdjustRewardsHandler(
    ICustomerDirectory customers,
    IUnitOfWork unitOfWork,
    IRewardAccountRepository accounts,
    IAppSettings settings,
    IAuditTrail audit,
    IAdminUserDirectory admins,
    ICurrentActor actor,
    TimeProvider timeProvider) : ICommandHandler<AdjustRewardsCommand, Result<AdminRewardLedgerItem>>
{
    public const string AuditEntityType = "reward_adjustment";

    public async Task<Result<AdminRewardLedgerItem>> HandleAsync(AdjustRewardsCommand command, CancellationToken cancellationToken)
    {
        if (actor is not { Kind: ActorKind.Admin, Id: { } adminId })
        {
            throw new InvalidOperationException("Only an admin can adjust reward credit.");
        }

        if (!await customers.ExistsAsync(command.CustomerId, cancellationToken))
        {
            return RewardErrors.CustomerNotFound;
        }

        var result = await ApplyAsync(command, adminId, cancellationToken);
        if (result.IsFailure)
        {
            return result.Error;
        }

        var names = await admins.GetByIdsAsync([adminId], cancellationToken);
        return AdminRewardLedgerItems.From(result.Value, new Dictionary<Guid, OrderReference>(), names);
    }

    private async Task<Result<AdminRewardLedgerRow>> ApplyAsync(AdjustRewardsCommand command, Guid adminId, CancellationToken cancellationToken)
    {
        var amount = command.Request.Amount;
        var reason = (command.Request.Reason ?? string.Empty).Trim();
        var isAddition = amount > 0;

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var expiresInDays = isAddition ? (await settings.GetRewardsAsync(cancellationToken)).DefaultExpiryDays : 0;

        accounts.BeginOperation();
        var now = StorableNow();
        var account = await accounts.LockForAdjustmentAsync(command.CustomerId, command.IdempotencyKey, createIfMissing: isAddition, now, cancellationToken);
        var (outcome, entry) = account.Adjust(command.IdempotencyKey, amount, reason, adminId, expiresInDays, now);
        switch (outcome)
        {
            case RewardAdjustmentOutcome.InsufficientCredit:
                return RewardErrors.InsufficientBalance;
            case RewardAdjustmentOutcome.KeyConflict:
                return RewardErrors.IdempotencyKeyReused;
            case RewardAdjustmentOutcome.AlreadyApplied:
                return AdminRewardLedgerItems.Row(entry!);
        }

        accounts.AddNewRows(account);
        audit.Record(
            AuditEntityType, "create", entry!.Id, before: null, after: new { command.CustomerId, amount, reason, expiresAt = entry.ExpiresAt?.UtcDateTime });
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConstraintViolationException ex) when (ex.ConstraintName == RewardConstraints.LedgerSource)
        {
            // The same key at the same moment for another customer: their balance rows are different locks.
            return RewardErrors.IdempotencyKeyReused;
        }

        await transaction.CommitAsync(cancellationToken);
        return AdminRewardLedgerItems.Row(entry);
    }

    /// <summary>PostgreSQL keeps microseconds: a repeat, which reads the row, must give the same times as the first answer.</summary>
    private DateTimeOffset StorableNow()
    {
        var now = timeProvider.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}

internal static class AdminRewardLedgerItems
{
    public static Guid? OrderIdOf(AdminRewardLedgerRow row) => row.Type is RewardEntryType.Spent or RewardEntryType.SpendReversed ? row.SourceId : null;

    public static AdminRewardLedgerRow Row(RewardLedgerEntry entry) =>
        new(
            entry.Id,
            entry.EntryType,
            entry.State,
            entry.Amount,
            entry.RemainingAmount,
            entry.SourceId,
            entry.Reason,
            entry.CreatedByAdminId,
            entry.ExpiresAt,
            entry.CreatedAt);

    public static AdminRewardLedgerItem From(
        AdminRewardLedgerRow row, IReadOnlyDictionary<Guid, OrderReference> orders, IReadOnlyDictionary<Guid, AdminUserSummary> admins)
    {
        var orderId = OrderIdOf(row);
        return new AdminRewardLedgerItem(
            row.Id,
            row.Type,
            row.State,
            row.Amount,
            row.Remaining,
            RewardLedgerLabels.For(row.Type, row.State),
            row.Reason,
            orderId,
            orderId is { } order ? orders.GetValueOrDefault(order)?.OrderNumber : null,
            row.CreatedByAdminId is { } admin ? admins.GetValueOrDefault(admin)?.FullName : null,
            row.ExpiresAt?.UtcDateTime,
            row.CreatedAt.UtcDateTime);
    }
}
