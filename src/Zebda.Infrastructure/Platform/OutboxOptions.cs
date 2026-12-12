using System.ComponentModel.DataAnnotations;

namespace Zebda.Infrastructure.Platform;

/// <summary>Outbox dispatcher settings (section <c>Outbox</c>).</summary>
public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";

    [Range(1, 1000)]
    public int BatchSize { get; set; } = 50;

    [Range(1, 3600)]
    public int PollIntervalSeconds { get; set; } = 5;

    [Range(1, 1000)]
    public int MaxAttempts { get; set; } = 10;

    /// <summary>Processed rows older than this are deleted by <c>platform.purge-outbox-messages</c> (D-047).</summary>
    [Range(1, 365)]
    public int ProcessedRetentionDays { get; set; } = 30;
}
