using Zebda.Domain.Common;

namespace Zebda.Domain.Notifications;

/// <summary>
/// An in-app notification of a customer (05 §3.8): the durable record of what was pushed. Written <c>Pending</c>
/// before the push, then the push outcome is recorded once; the customer marks it read. Not auditable.
/// </summary>
public sealed class Notification : Entity
{
    private Notification(Guid id)
        : base(id)
    {
    }

    public Guid CustomerId { get; private set; }

    public NotificationType Type { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    public NotificationData Data { get; private set; } = null!;

    /// <summary>Unique (<c>ux_notifications_dedupe_key</c>); makes the outbox handler idempotent.</summary>
    public string DedupeKey { get; private set; } = string.Empty;

    public DateTimeOffset? ReadAt { get; private set; }

    public PushStatus PushStatus { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsRead => ReadAt is not null;

    public static Notification Create(
        Guid customerId,
        NotificationType type,
        NotificationCopy copy,
        NotificationData data,
        string dedupeKey,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(copy);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentException.ThrowIfNullOrWhiteSpace(copy.Title);
        ArgumentException.ThrowIfNullOrWhiteSpace(copy.Body);
        ArgumentException.ThrowIfNullOrWhiteSpace(dedupeKey);
        if (customerId == Guid.Empty)
        {
            throw new ArgumentException("The customer id must not be empty.", nameof(customerId));
        }

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown notification type.");
        }

        return new Notification(Guid.CreateVersion7())
        {
            CustomerId = customerId,
            Type = type,
            Title = copy.Title,
            Body = copy.Body,
            Data = data,
            DedupeKey = dedupeKey,
            PushStatus = PushStatus.Pending,
            CreatedAt = now,
        };
    }

    /// <summary>
    /// Records the push outcome (<c>Sent</c>, <c>Failed</c> or <c>Skipped</c>) of a <c>Pending</c> row. A row that is
    /// no longer <c>Pending</c> was already handled, so recording again is a programming error.
    /// </summary>
    public void RecordPush(PushStatus outcome)
    {
        if (outcome == PushStatus.Pending || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "The outcome is Sent, Failed or Skipped.");
        }

        if (PushStatus != PushStatus.Pending)
        {
            throw new InvalidOperationException($"The push outcome was already recorded ({PushStatus}).");
        }

        PushStatus = outcome;
    }

    /// <summary>Marks the notification read once; returns <c>false</c> when it already was (the first read time stays).</summary>
    public bool MarkRead(DateTimeOffset now)
    {
        if (ReadAt is not null)
        {
            return false;
        }

        ReadAt = now;
        return true;
    }
}
