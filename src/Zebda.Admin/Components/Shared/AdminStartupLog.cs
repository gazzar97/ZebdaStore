namespace Zebda.Admin.Components.Shared;

/// <summary>Start-up diagnostics for the Admin host.</summary>
public static partial class AdminStartupLog
{
    /// <summary>Warns when Cairo tz data is missing: times would be shown and filtered at a fixed UTC+2, ignoring DST.</summary>
    public static void WarnIfCairoTimeZoneMissing(ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        if (!AdminFormat.CairoTimeZoneFound)
        {
            LogCairoMissing(logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Time zone Africa/Cairo not found (install tzdata); using a fixed UTC+2 offset without daylight saving time")]
    private static partial void LogCairoMissing(ILogger logger);
}
