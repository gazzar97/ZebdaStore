using Microsoft.Extensions.Logging;
using Zebda.Application.Abstractions;
using Zebda.Application.Identity.Contracts;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Application.Ordering.Contracts;
using Zebda.Domain.Notifications;

namespace Zebda.Application.Notifications.Handlers;

/// <summary>
/// <c>OrderStatusChanged</c> → an <c>OrderStatus</c> notification and its push (04 §4.10, D-053):
/// <list type="number">
/// <item>copy from <see cref="OrderStatusCopy"/> by status name; nothing for <c>Pending</c> or a customer cancellation;</item>
/// <item>insert the row <c>ON CONFLICT (dedupe_key) DO NOTHING</c>, auto-committed before anything is sent;</item>
/// <item>load the row in this scope; a row that is no longer <c>Pending</c> was already handled → return;</item>
/// <item>no device token → <c>Skipped</c> without calling the sender; else one send (one message per token,
/// sequential in the sender), <c>Sent</c> if any device accepted, else <c>Failed</c>;</item>
/// <item>record the outcome on the row and save it;</item>
/// <item>only then prune each <c>InvalidToken</c> through Identity (a failing prune propagates; the outbox retry finds
/// the row no longer <c>Pending</c> and returns, so the push is never sent twice).</item>
/// </list>
/// The push is never retried; a <c>Pending</c> row left by a crash before the outcome was saved is pushed when the
/// outbox retries the event.
/// </summary>
internal sealed partial class OrderStatusNotificationHandler(
    INotificationRepository notifications,
    IPushTokenDirectory pushTokens,
    IPushSender pushSender,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<OrderStatusNotificationHandler> logger) : IDomainEventHandler<OrderStatusChanged>
{
    public async Task HandleAsync(OrderStatusChanged domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var toStatus = domainEvent.To.ToString();
        var cancelledByCustomer = domainEvent.To == OrderStatusKind.Cancelled && domainEvent.Actor == OrderActorKind.Customer;
        var copy = OrderStatusCopy.For(domainEvent.OrderNumber, toStatus, cancelledByCustomer);
        if (copy is null)
        {
            return;
        }

        var data = NotificationData.ForOrder(domainEvent.OrderId);
        if (!NotificationDeepLinks.IsAllowed(data.DeepLink))
        {
            throw new InvalidOperationException($"The deep link of order {domainEvent.OrderId} is not on the allow-list.");
        }

        var dedupeKey = OrderStatusCopy.DedupeKey(domainEvent.OrderId, toStatus);
        var candidate = Notification.Create(
            domainEvent.CustomerId, NotificationType.OrderStatus, copy, data, dedupeKey, timeProvider.GetUtcNow());
        await notifications.AddIfAbsentAsync(candidate, cancellationToken);

        var notification = await notifications.GetByDedupeKeyAsync(dedupeKey, cancellationToken)
            ?? throw new InvalidOperationException($"Notification '{dedupeKey}' vanished after its insert.");
        if (notification.PushStatus != PushStatus.Pending)
        {
            LogAlreadyHandled(logger, notification.Id, notification.PushStatus);
            return;
        }

        var targets = await pushTokens.GetTokensAsync(notification.CustomerId, cancellationToken);
        var outcome = PushStatus.Skipped;
        List<string> invalidTokens = [];
        if (targets.Count > 0)
        {
            var message = new PushMessage(
                notification.Id,
                notification.CustomerId,
                notification.Type.ToString(),
                notification.Title,
                notification.Body,
                notification.Data.DeepLink);
            var deliveries = await pushSender.SendAsync(message, targets, cancellationToken);

            outcome = deliveries.Any(d => d.Outcome == PushDeliveryOutcome.Sent) ? PushStatus.Sent : PushStatus.Failed;
            invalidTokens = deliveries.Where(d => d.Outcome == PushDeliveryOutcome.InvalidToken).Select(d => d.Target.Token).ToList();
        }

        // The outcome is stored before pruning: if a prune fails, the outbox retry finds a non-Pending row and never
        // sends the push again (the token is pruned on a later push instead).
        notification.RecordPush(outcome);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        foreach (var token in invalidTokens)
        {
            await pushTokens.RemoveTokenAsync(token, cancellationToken);
        }

        LogHandled(logger, notification.Id, notification.CustomerId, outcome, targets.Count, invalidTokens.Count);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Notification {NotificationId} for customer {CustomerId}: push {PushStatus} ({DeviceCount} device(s), {InvalidTokenCount} invalid token(s) removed)")]
    private static partial void LogHandled(ILogger logger, Guid notificationId, Guid customerId, PushStatus pushStatus, int deviceCount, int invalidTokenCount);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Notification {NotificationId} was already handled (push {PushStatus})")]
    private static partial void LogAlreadyHandled(ILogger logger, Guid notificationId, PushStatus pushStatus);
}
