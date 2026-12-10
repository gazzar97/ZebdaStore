using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform;

/// <summary>Daily Hangfire job deleting idempotency keys whose 24 h lifetime has ended.</summary>
public sealed partial class PurgeIdempotencyKeysJob(
    ZebdaDbContext dbContext,
    TimeProvider timeProvider,
    ILogger<PurgeIdempotencyKeysJob> logger)
{
    public const string JobId = "platform.purge-idempotency-keys";

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var deleted = await dbContext.IdempotencyKeys
            .Where(r => r.ExpiresAt < now)
            .ExecuteDeleteAsync(cancellationToken);

        LogPurged(logger, deleted);
        return deleted;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged {Count} expired idempotency keys")]
    private static partial void LogPurged(ILogger logger, int count);
}
