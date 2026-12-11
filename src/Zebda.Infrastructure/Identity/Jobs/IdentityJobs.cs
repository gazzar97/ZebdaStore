using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity.Jobs;

/// <summary>
/// Daily: customers in <c>PendingDeletion</c> for 30 days are anonymised (tombstone phone, placeholder name, no
/// e-mail/addresses/devices/refresh tokens) and <c>CustomerAnonymized</c> is written to the outbox in the same
/// transaction (docs/05 §5). Idempotent.
/// <para>
/// Each customer is processed in its own transaction under the per-phone advisory lock that OTP verification also
/// takes (D-033 reactivation), and is re-read and re-checked under that lock: a customer who signed in after being
/// selected stays <c>Active</c> and keeps phone, name and refresh tokens.
/// </para>
/// </summary>
public sealed partial class AnonymiseCustomersJob(
    ZebdaDbContext dbContext,
    IPhoneLock phoneLock,
    IOutbox outbox,
    TimeProvider timeProvider,
    ILogger<AnonymiseCustomersJob> logger)
{
    public const string JobId = "identity.anonymise-customers";

    public const int BatchSize = 100;

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var total = 0;
        var seen = new List<Guid>();

        while (true)
        {
            // Customers skipped under the lock (reactivated meanwhile) are no longer PendingDeletion; "seen" only
            // guards against looping on a row that could not be anonymised for any other reason.
            var due = await SelectDueAsync(now, seen, cancellationToken);
            if (due.Count == 0)
            {
                break;
            }

            total += await ProcessAsync(due, now, cancellationToken);
            seen.AddRange(due.Select(d => d.Id));
        }

        LogAnonymised(logger, total);
        return total;
    }

    /// <summary>Up to <see cref="BatchSize"/> customers due for anonymisation at <paramref name="now"/>, excluding <paramref name="exclude"/>.</summary>
    public async Task<IReadOnlyList<(Guid Id, string PhoneE164)>> SelectDueAsync(DateTimeOffset now, IReadOnlyCollection<Guid> exclude, CancellationToken cancellationToken)
    {
        var cutoff = now - Customer.DeletionGracePeriod;
        var rows = await dbContext.Customers.AsNoTracking()
            .Where(c => c.Status == CustomerStatus.PendingDeletion && c.DeletionRequestedAt <= cutoff)
            .Where(c => !exclude.Contains(c.Id))
            .OrderBy(c => c.Id)
            .Select(c => new { c.Id, c.PhoneE164 })
            .Take(BatchSize)
            .ToListAsync(cancellationToken);
        return rows.Select(r => (r.Id, r.PhoneE164)).ToList();
    }

    /// <summary>Anonymises the selected customers that are still due when re-read under their phone lock.</summary>
    public async Task<int> ProcessAsync(IReadOnlyList<(Guid Id, string PhoneE164)> due, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var anonymised = 0;
        foreach (var (id, phoneE164) in due)
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
            await phoneLock.LockAsync(phoneE164, cancellationToken);

            var customer = await dbContext.Customers
                .Include(c => c.Addresses)
                .Include(c => c.Devices)
                .SingleOrDefaultAsync(c => c.Id == id, cancellationToken);
            if (customer is not null && customer.Anonymize(now))
            {
                foreach (var domainEvent in customer.DomainEvents)
                {
                    outbox.Enqueue(domainEvent);
                }

                customer.ClearDomainEvents();
                await dbContext.RefreshTokens.Where(t => t.CustomerId == id).ExecuteDeleteAsync(cancellationToken);
                await dbContext.SaveChangesAsync(cancellationToken);
                anonymised++;
            }

            await transaction.CommitAsync(cancellationToken);
            dbContext.ChangeTracker.Clear();
        }

        return anonymised;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Anonymised {Count} customers")]
    private static partial void LogAnonymised(ILogger logger, int count);
}

/// <summary>Daily: deletes OTP challenges older than 7 days (docs/05 §5).</summary>
public sealed partial class PurgeOtpChallengesJob(ZebdaDbContext dbContext, TimeProvider timeProvider, ILogger<PurgeOtpChallengesJob> logger)
{
    public const string JobId = "identity.purge-otp-challenges";

    public static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow() - Retention;
        var deleted = await dbContext.OtpChallenges.Where(c => c.CreatedAt < cutoff).ExecuteDeleteAsync(cancellationToken);
        LogPurged(logger, deleted);
        return deleted;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged {Count} OTP challenges")]
    private static partial void LogPurged(ILogger logger, int count);
}

/// <summary>Daily: deletes customer and admin refresh tokens expired more than 30 days ago (docs/05 §5).</summary>
public sealed partial class PurgeRefreshTokensJob(ZebdaDbContext dbContext, TimeProvider timeProvider, ILogger<PurgeRefreshTokensJob> logger)
{
    public const string JobId = "identity.purge-refresh-tokens";

    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow() - Retention;
        var customers = await dbContext.RefreshTokens.Where(t => t.ExpiresAt < cutoff).ExecuteDeleteAsync(cancellationToken);
        var admins = await dbContext.AdminRefreshTokens.Where(t => t.ExpiresAt < cutoff).ExecuteDeleteAsync(cancellationToken);
        LogPurged(logger, customers, admins);
        return customers + admins;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged {CustomerCount} customer and {AdminCount} admin refresh tokens")]
    private static partial void LogPurged(ILogger logger, int customerCount, int adminCount);
}
