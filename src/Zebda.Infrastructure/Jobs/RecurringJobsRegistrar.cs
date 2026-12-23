using Hangfire;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Zebda.Infrastructure.Identity.Jobs;
using Zebda.Infrastructure.Notifications;
using Zebda.Infrastructure.Platform;
using Zebda.Infrastructure.Rewards.Jobs;

namespace Zebda.Infrastructure.Jobs;

/// <summary>
/// Registers recurring Hangfire jobs once storage is reachable. Retries in the background so the API can start
/// (and report <c>/health/ready</c> = 503) while the database is unavailable.
/// </summary>
public sealed partial class RecurringJobsRegistrar(
    IServiceProvider services,
    TimeProvider timeProvider,
    ILogger<RecurringJobsRegistrar> logger) : BackgroundService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                Register(services.GetRequiredService<IRecurringJobManager>());
                LogRegistered(logger);
                return;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogRegistrationFailed(logger, ex);
            }

            try
            {
                await Task.Delay(RetryDelay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    public static void Register(IRecurringJobManager manager)
    {
        ArgumentNullException.ThrowIfNull(manager);

        manager.AddOrUpdate<PurgeIdempotencyKeysJob>(
            PurgeIdempotencyKeysJob.JobId,
            job => job.RunAsync(CancellationToken.None),
            Cron.Daily());

        manager.AddOrUpdate<PurgeOutboxMessagesJob>(
            PurgeOutboxMessagesJob.JobId,
            job => job.RunAsync(CancellationToken.None),
            Cron.Daily());

        manager.AddOrUpdate<AnonymiseCustomersJob>(
            AnonymiseCustomersJob.JobId,
            job => job.RunAsync(CancellationToken.None),
            Cron.Daily());

        manager.AddOrUpdate<PurgeOtpChallengesJob>(
            PurgeOtpChallengesJob.JobId,
            job => job.RunAsync(CancellationToken.None),
            Cron.Daily());

        manager.AddOrUpdate<PurgeRefreshTokensJob>(
            PurgeRefreshTokensJob.JobId,
            job => job.RunAsync(CancellationToken.None),
            Cron.Daily());

        manager.AddOrUpdate<PurgeNotificationsJob>(
            PurgeNotificationsJob.JobId,
            job => job.RunAsync(CancellationToken.None),
            Cron.Daily());

        manager.AddOrUpdate<ExpireRewardCreditJob>(
            ExpireRewardCreditJob.JobId,
            job => job.RunAsync(CancellationToken.None),
            Cron.Daily());

        manager.AddOrUpdate<ReconcileRewardBalancesJob>(
            ReconcileRewardBalancesJob.JobId,
            job => job.RunAsync(CancellationToken.None),
            Cron.Daily());

        manager.AddOrUpdate<ReportFailedOutboxJob>(
            ReportFailedOutboxJob.JobId,
            job => job.RunAsync(CancellationToken.None),
            Cron.Daily());
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Recurring jobs registered")]
    private static partial void LogRegistered(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Registering recurring jobs failed; retrying")]
    private static partial void LogRegistrationFailed(ILogger logger, Exception exception);
}
