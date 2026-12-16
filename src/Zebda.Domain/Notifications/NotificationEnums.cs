namespace Zebda.Domain.Notifications;

/// <summary>Stored as text (<c>notifications.type</c>, CHECK). P4 has only <c>OrderStatus</c>; P5 adds the group/reward types of 07 §4.</summary>
public enum NotificationType
{
    OrderStatus,
}

/// <summary>Stored as text (<c>notifications.push_status</c>, CHECK); 05 §3.8.</summary>
public enum PushStatus
{
    /// <summary>Row written, push not attempted yet (also what a crash between insert and send leaves behind).</summary>
    Pending,

    /// <summary>At least one device accepted the push.</summary>
    Sent,

    /// <summary>Every device failed.</summary>
    Failed,

    /// <summary>No device token, or push disabled.</summary>
    Skipped,
}
