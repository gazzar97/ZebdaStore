using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform;

/// <summary>
/// Daily Hangfire job deleting outbox rows processed more than <c>Outbox:ProcessedRetentionDays</c> ago (05 §5, D-047).
/// Unprocessed rows (including those past <c>MaxAttempts</c>) are never deleted.
/// </summary>
public sealed partial class PurgeOutboxMessagesJob(
    ZebdaDbContext dbContext,
    TimeProvider timeProvider,
    IOptions<OutboxOptions> options,
    ILogger<PurgeOutboxMessagesJob> logger)
{
    public const string JobId = "platform.purge-outbox-messages";

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var processedBefore = timeProvider.GetUtcNow().AddDays(-options.Value.ProcessedRetentionDays);
        var deleted = await dbContext.OutboxMessages
            .Where(m => m.ProcessedAt != null && m.ProcessedAt < processedBefore)
            .ExecuteDeleteAsync(cancellationToken);

        LogPurged(logger, deleted);
        return deleted;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged {Count} processed outbox messages")]
    private static partial void LogPurged(ILogger logger, int count);
}
