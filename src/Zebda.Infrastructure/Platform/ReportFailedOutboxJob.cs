using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Platform;

/// <summary>
/// Daily: one error while the outbox holds messages it gave up on (05 §3.9), because their effects are missing, for example credit
/// that a cancelled order did not give back. Counts and event types only, never a payload.
/// </summary>
public sealed partial class ReportFailedOutboxJob(ZebdaDbContext dbContext, IOptions<OutboxOptions> options, ILogger<ReportFailedOutboxJob> logger)
{
    public const string JobId = "platform.report-failed-outbox";

    /// <summary>Returns the number of messages that gave up.</summary>
    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var maxAttempts = options.Value.MaxAttempts;
        var failed = await dbContext.OutboxMessages.AsNoTracking()
            .Where(m => m.ProcessedAt == null && m.Attempts >= maxAttempts)
            .GroupBy(m => m.Type)
            .Select(g => new { Type = g.Key, Count = g.Count(), Oldest = g.Min(m => m.OccurredAt) })
            .OrderBy(g => g.Type)
            .ToListAsync(cancellationToken);
        if (failed.Count == 0)
        {
            return 0;
        }

        var total = failed.Sum(f => f.Count);
        LogFailed(logger, total, string.Join(", ", failed.Select(f => $"{f.Type}: {f.Count}")), failed.Min(f => f.Oldest));
        return total;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "{Count} outbox messages gave up and stay unprocessed ({EventTypes}); the oldest is from {OldestOccurredAt:O}")]
    private static partial void LogFailed(ILogger logger, int count, string eventTypes, DateTimeOffset oldestOccurredAt);
}
