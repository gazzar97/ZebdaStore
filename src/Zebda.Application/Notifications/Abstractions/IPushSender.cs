using Zebda.Application.Identity.Contracts;

namespace Zebda.Application.Notifications.Abstractions;

/// <summary>
/// The push of one notification (04 §4.10): <c>notification {title, body}</c> + <c>data {notificationId, type,
/// deepLink}</c>. <see cref="CustomerId"/> is only for logs; the body is never logged.
/// </summary>
public sealed record PushMessage(Guid NotificationId, Guid CustomerId, string Type, string Title, string Body, string DeepLink)
{
    /// <summary>Keeps title and body out of <c>ToString()</c>.</summary>
    public override string ToString() => $"PushMessage {{ NotificationId = {NotificationId}, CustomerId = {CustomerId}, Type = {Type} }}";
}

/// <summary>Result of sending to one device.</summary>
public enum PushDeliveryOutcome
{
    /// <summary>The push service accepted the message.</summary>
    Sent,

    /// <summary>The token is no longer valid (FCM <c>UNREGISTERED</c> / <c>INVALID_ARGUMENT</c>); the caller prunes it.</summary>
    InvalidToken,

    /// <summary>Any other error or a timeout. Not retried (the in-app row is the durable record).</summary>
    Failed,
}

/// <summary>Outcome per target, in the order of the targets.</summary>
public sealed record PushDelivery(PushTarget Target, PushDeliveryOutcome Outcome);

/// <summary>Sends pushes (adapters: FCM HTTP v1, console). Never throws for a per-target failure.</summary>
public interface IPushSender
{
    Task<IReadOnlyList<PushDelivery>> SendAsync(PushMessage message, IReadOnlyList<PushTarget> targets, CancellationToken cancellationToken);
}
