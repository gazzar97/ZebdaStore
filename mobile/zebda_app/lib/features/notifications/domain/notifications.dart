/// In-app notifications (06 §2.2, NTF-02). Rows are written by the API;
/// the app lists them and marks them read.
library;

/// `NotificationType` (06 §2.2). [unknown] keeps exhaustive switches and
/// future types safe; it is not reachable from the wire in P4 (an unknown
/// wire value fails the whole call, D-040).
enum NotificationType { orderStatus, unknown }

/// One inbox row.
final class AppNotification {
  const AppNotification({
    required this.id,
    required this.type,
    required this.title,
    required this.body,
    required this.deepLink,
    required this.isRead,
    required this.createdAt,
  });

  final String id;
  final NotificationType type;

  /// Arabic, from the API.
  final String title;
  final String body;

  /// App path from the API; opened only through the deep-link allow-list.
  final String deepLink;
  final bool isRead;

  /// UTC.
  final DateTime createdAt;
}

/// `GET /me/notifications`: the newest 50 rows and the unread count of all
/// rows.
final class NotificationsInbox {
  const NotificationsInbox({required this.items, required this.unreadCount});

  /// No customer session: nothing to show, no request made.
  static const empty = NotificationsInbox(items: [], unreadCount: 0);

  /// Newest first.
  final List<AppNotification> items;
  final int unreadCount;
}

/// Notifications endpoints (06 §2.2). Every method throws `ApiFailure`.
abstract interface class NotificationsRepository {
  Future<NotificationsInbox> list();

  /// `POST /me/notifications/read` with `{ids: [...]}`.
  Future<void> markRead(List<String> ids);

  /// `POST /me/notifications/read` with `{all: true}`.
  Future<void> markAllRead();
}
