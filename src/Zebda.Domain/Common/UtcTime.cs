namespace Zebda.Domain.Common;

/// <summary>Times as they are stored: UTC and cut to microseconds, the precision of PostgreSQL.</summary>
public static class UtcTime
{
    /// <summary>The same moment as it will be read back. Npgsql refuses an offset other than zero.</summary>
    public static DateTimeOffset ToStored(DateTimeOffset value) =>
        new(value.UtcTicks - (value.UtcTicks % TimeSpan.TicksPerMicrosecond), TimeSpan.Zero);
}
