using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Zebda.Application.Abstractions;
using Zebda.Application.Rewards.Abstractions;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Rewards.Jobs;

/// <summary>
/// Daily: writes the <c>Expired</c> row of every lot past its expiry (05 §3.7). The credit was already unusable; this completes
/// the history and the balance.
/// <para>
/// Each customer has their own transaction and DI scope, and their lots are read after the balance row is locked. So the job can
/// run next to checkouts and next to itself. A customer that fails does not stop the others, but the run fails at the end, so
/// Hangfire shows and repeats it.
/// </para>
/// </summary>
public sealed partial class ExpireRewardCreditJob(
    ZebdaDbContext dbContext,
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<ExpireRewardCreditJob> logger)
{
    public const string JobId = "rewards.expire-credit";

    public const int PageSize = 100;

    /// <summary>Returns the number of lots expired.</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var (expired, failed) = (0, 0);
        var after = Guid.Empty;
        List<Guid> page;
        do
        {
            page = await SelectDueAsync(now, after, cancellationToken);
            foreach (var customerId in page)
            {
                after = customerId;
                try
                {
                    expired += await ExpireAsync(customerId, now, cancellationToken);
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    failed++;
                    LogCustomerFailed(logger, ex, customerId);
                }
            }
        }
        while (page.Count == PageSize);

        LogExpired(logger, expired);
        return failed == 0 ? expired : throw new InvalidOperationException($"The reward credit of {failed} customer(s) could not be expired; see the log.");
    }

    /// <summary>Ascending ids after <paramref name="after"/>, so a customer that fails is not selected again and the run ends.</summary>
    private Task<List<Guid>> SelectDueAsync(DateTimeOffset now, Guid after, CancellationToken cancellationToken) =>
        dbContext.RewardLedger.AsNoTracking()
            .Where(e => e.RemainingAmount > 0 && e.ExpiresAt <= now && e.CustomerId > after)
            .Select(e => e.CustomerId)
            .Distinct()
            .OrderBy(id => id)
            .Take(PageSize)
            .ToListAsync(cancellationToken);

    private async Task<int> ExpireAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var accounts = scope.ServiceProvider.GetRequiredService<IRewardAccountRepository>();

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        accounts.BeginOperation();
        var account = await accounts.LockForExpiryAsync(customerId, cancellationToken)
            ?? throw new InvalidOperationException($"Customer {customerId} has reward credit but no balance row.");
        account.ExpireDue(now);
        accounts.AddNewRows(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return account.NewEntries.Count;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Expired {Count} reward credit lots")]
    private static partial void LogExpired(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Expiring the reward credit of customer {CustomerId} failed")]
    private static partial void LogCustomerFailed(ILogger logger, Exception exception, Guid customerId);
}
