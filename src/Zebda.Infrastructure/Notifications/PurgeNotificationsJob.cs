using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Notifications;

/// <summary>Daily: deletes notifications created more than <c>Notifications:RetentionDays</c> ago (05 §3.8, §5).</summary>
public sealed partial class PurgeNotificationsJob(
    ZebdaDbContext dbContext,
    TimeProvider timeProvider,
    IOptions<NotificationsOptions> options,
    ILogger<PurgeNotificationsJob> logger)
{
    public const string JobId = "notifications.purge-notifications";

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow().AddDays(-options.Value.RetentionDays);
        var deleted = await dbContext.Notifications.Where(n => n.CreatedAt < cutoff).ExecuteDeleteAsync(cancellationToken);
        LogPurged(logger, deleted);
        return deleted;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Purged {Count} notifications")]
    private static partial void LogPurged(ILogger logger, int count);
}
