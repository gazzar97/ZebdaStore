namespace Zebda.Admin.Components.Shared;

/// <summary>Whether this machine knows the Cairo time zone (<see cref="AdminFormat.CairoTimeZoneFound"/>), checked at the start.</summary>
public sealed record CairoTimeZone(bool Found);

/// <summary>Start-up diagnostics for the Admin host.</summary>
public static partial class AdminStartupLog
{
    public const string CairoMissing =
        "The time zone Africa/Cairo (or Egypt Standard Time) was not found on this machine; install tzdata. Without it, times entered in the Admin would be saved wrongly.";

    /// <summary>Without Cairo tz data times would be shown, filtered and saved at a fixed UTC+2, ignoring DST: only Development may start.</summary>
    public static void CheckCairoTimeZone(ILogger logger, IHostEnvironment environment, bool found)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(environment);
        if (found)
        {
            return;
        }

        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException(CairoMissing);
        }

        LogCairoMissing(logger);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Time zone Africa/Cairo not found (install tzdata); using a fixed UTC+2 offset without daylight saving time")]
    private static partial void LogCairoMissing(ILogger logger);
}
