using Zebda.Application.Abstractions;
using Zebda.Application.Notifications.Abstractions;
using Zebda.Domain.Common;

namespace Zebda.Application.Notifications.Inbox;

/// <summary>
/// <c>GET /me/notifications</c> (06 §2.2, NTF-02): the caller's newest <see cref="MaxItems"/> rows, newest first, and the
/// number of all their unread rows. Only the caller's own rows.
/// </summary>
internal sealed class ListNotificationsQueryHandler(INotificationRepository notifications) : IQueryHandler<ListNotificationsQuery, NotificationsResponse>
{
    /// <summary>06 §2.2: at most 50 items, no paging.</summary>
    public const int MaxItems = 50;

    public async Task<NotificationsResponse> HandleAsync(ListNotificationsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var rows = await notifications.ListNewestAsync(query.CustomerId, MaxItems, cancellationToken);
        var unreadCount = await notifications.CountUnreadAsync(query.CustomerId, cancellationToken);

        var items = rows
            .Select(n => new NotificationItem(n.Id, n.Type, n.Title, n.Body, n.Data.DeepLink, n.IsRead, n.CreatedAt.UtcDateTime))
            .ToList();
        return new NotificationsResponse(items, unreadCount);
    }
}

/// <summary>
/// <c>POST /me/notifications/read</c> (06 §2.2): marks the given ids (or, with <c>all: true</c>, every row) of the caller
/// read in one statement. Other customers' and unknown ids are ignored, already-read rows keep their <c>read_at</c>;
/// idempotent. The request shape is checked by <see cref="MarkNotificationsReadRequestValidator"/> before this runs.
/// </summary>
internal sealed class MarkNotificationsReadHandler(INotificationRepository notifications, TimeProvider clock)
    : ICommandHandler<MarkNotificationsReadCommand, Result>
{
    public async Task<Result> HandleAsync(MarkNotificationsReadCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var request = command.Request;
        IReadOnlyCollection<Guid>? ids = request.All == true
            ? null
            : request.Ids is { Count: > 0 } given
                ? given.Distinct().ToList()
                : throw new ArgumentException("Either ids or all: true is required (validated by the endpoint).", nameof(command));

        await notifications.MarkReadAsync(command.CustomerId, ids, clock.GetUtcNow(), cancellationToken);
        return Result.Success();
    }
}
