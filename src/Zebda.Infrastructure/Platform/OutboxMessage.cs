namespace Zebda.Infrastructure.Platform;

/// <summary>Row of <c>platform.outbox_messages</c>.</summary>
public sealed class OutboxMessage
{
    public Guid Id { get; set; }

    /// <summary>Full CLR type name of the domain event.</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Event serialised as JSON (<c>jsonb</c>).</summary>
    public string Payload { get; set; } = string.Empty;

    public DateTimeOffset OccurredAt { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public int Attempts { get; set; }

    public string? LastError { get; set; }

    /// <summary>Earliest time of the next try after a failure; null = due now (or, past the last attempt, never).</summary>
    public DateTimeOffset? NextAttemptAt { get; set; }
}
