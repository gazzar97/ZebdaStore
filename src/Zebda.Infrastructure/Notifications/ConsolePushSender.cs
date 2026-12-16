using Microsoft.Extensions.Logging;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Notifications.Abstractions;

namespace Zebda.Infrastructure.Notifications;

/// <summary>
/// Development/Testing push provider (<c>Notifications:Push:Provider = Console</c>): logs the notification type, the
/// customer id and the device count only — never a token, a title or a body — and reports every device as sent.
/// </summary>
public sealed partial class ConsolePushSender(ILogger<ConsolePushSender> logger) : IPushSender
{
    public Task<IReadOnlyList<PushDelivery>> SendAsync(PushMessage message, IReadOnlyList<PushTarget> targets, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(targets);

        LogPush(logger, message.Type, message.NotificationId, message.CustomerId, targets.Count);
        IReadOnlyList<PushDelivery> deliveries = targets.Select(t => new PushDelivery(t, PushDeliveryOutcome.Sent)).ToList();
        return Task.FromResult(deliveries);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Push (console provider) {NotificationType} {NotificationId} to customer {CustomerId} on {DeviceCount} device(s)")]
    private static partial void LogPush(ILogger logger, string notificationType, Guid notificationId, Guid customerId, int deviceCount);
}
