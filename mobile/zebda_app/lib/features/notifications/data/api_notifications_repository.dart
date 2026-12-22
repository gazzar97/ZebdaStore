import '../../../core/api/generated/zebda_api_client.dart' as api;
import '../../../core/network/helpers.dart';
import '../domain/notifications.dart';

/// [NotificationsRepository] over the generated `Notifications` client:
/// DTO -> domain mapping only. An unknown `type` fails inside the generated
/// parser, so the whole call becomes `UnexpectedFailure` (D-040).
final class ApiNotificationsRepository implements NotificationsRepository {
  const ApiNotificationsRepository(this._client);

  final api.ZebdaApiClient _client;

  @override
  Future<NotificationsInbox> list() => guardApi(() async {
    final r = await _client.notifications.listNotifications();
    return NotificationsInbox(
      items: List.unmodifiable(r.items.map(_item)),
      unreadCount: r.unreadCount,
    );
  });

  @override
  Future<void> markRead(List<String> ids) => guardApi(
    () => _client.notifications.markNotificationsRead(
      body: api.MarkNotificationsReadRequest(ids: ids),
    ),
  );

  @override
  Future<void> markAllRead() => guardApi(
    () => _client.notifications.markNotificationsRead(
      body: const api.MarkNotificationsReadRequest(all: true),
    ),
  );

  static AppNotification _item(api.NotificationItem r) => AppNotification(
    id: r.id,
    type: switch (r.type) {
      api.NotificationType.orderStatus => NotificationType.orderStatus,
    },
    title: r.title,
    body: r.body,
    deepLink: r.deepLink,
    isRead: r.isRead,
    createdAt: r.createdAt.toUtc(),
  );
}
