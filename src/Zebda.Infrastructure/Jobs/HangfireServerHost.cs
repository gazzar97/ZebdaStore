using Hangfire;
using Hangfire.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Zebda.Infrastructure.Jobs;

/// <summary>
/// Runs the Hangfire server once its PostgreSQL storage is reachable. Creating the storage connects to the database
/// (and installs the <c>hangfire</c> schema), so it is done here, in the background, with retries: the API host starts
/// and serves <c>/health/live</c> (and <c>/health/ready</c> = 503) while the database is unavailable.
/// </summary>
public sealed partial class HangfireServerHost(
    IServiceProvider services,
    TimeProvider timeProvider,
    ILogger<HangfireServerHost> logger) : BackgroundService
{
    internal static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        JobStorage? storage = null;
        while (storage is null)
        {
            try
            {
                storage = services.GetRequiredService<JobStorage>();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogWaitingForStorage(logger, ex, RetryDelay.TotalSeconds);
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

        var options = new BackgroundJobServerOptions
        {
            Activator = services.GetRequiredService<JobActivator>(),
            FilterProvider = services.GetService<IJobFilterProvider>() ?? JobFilterProviders.Providers,
        };

        using var server = new BackgroundJobServer(options, storage);
        LogStarted(logger);

        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Host is stopping.
        }

        server.SendStop();
        await server.WaitForShutdownAsync(CancellationToken.None);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Hangfire storage is not reachable; retrying in {Seconds} s")]
    private static partial void LogWaitingForStorage(ILogger logger, Exception exception, double seconds);

    [LoggerMessage(Level = LogLevel.Information, Message = "Hangfire server started")]
    private static partial void LogStarted(ILogger logger);
}
