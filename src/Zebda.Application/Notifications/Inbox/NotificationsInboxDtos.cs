using Zebda.Domain.Notifications;

namespace Zebda.Application.Notifications.Inbox;

/// <summary><c>GET /me/notifications</c> (06 §2.2): the caller's notifications, newest first.</summary>
public sealed record ListNotificationsQuery(Guid CustomerId);

/// <summary>An item of <see cref="NotificationsResponse"/>; <c>deepLink</c> is an app path from the 06 §2.2 allow-list.</summary>
public sealed record NotificationItem(
    Guid Id,
    NotificationType Type,
    string Title,
    string Body,
    string DeepLink,
    bool IsRead,
    DateTime CreatedAt);

/// <summary>
/// <c>200</c> of <c>GET /me/notifications</c> (06 §2.2): at most <see cref="ListNotificationsQueryHandler.MaxItems"/>
/// items, no paging; <c>unreadCount</c> counts every unread row of the customer, not only the returned ones.
/// </summary>
public sealed record NotificationsResponse(IReadOnlyList<NotificationItem> Items, int UnreadCount);

/// <summary>
/// <c>POST /me/notifications/read</c> body (06 §2.2): exactly one of <c>ids</c> (1–50 ids) or <c>all: true</c>
/// (<see cref="MarkNotificationsReadRequestValidator"/>).
/// </summary>
public sealed record MarkNotificationsReadRequest(IReadOnlyList<Guid>? Ids = null, bool? All = null);

public sealed record MarkNotificationsReadCommand(Guid CustomerId, MarkNotificationsReadRequest Request);
