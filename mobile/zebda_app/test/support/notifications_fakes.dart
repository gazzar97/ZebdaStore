import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/features/notifications/domain/notifications.dart';

class MockNotificationsRepository extends Mock
    implements NotificationsRepository {}

/// A mock with an empty inbox; marking succeeds.
MockNotificationsRepository emptyNotificationsRepository() {
  final repository = MockNotificationsRepository();
  stubNotifications(
    repository,
    const NotificationsInbox(items: [], unreadCount: 0),
  );
  return repository;
}

/// Stubs [repository]: `list()` answers [inbox], marking succeeds.
void stubNotifications(
  MockNotificationsRepository repository,
  NotificationsInbox inbox,
) {
  when(() => repository.list()).thenAnswer((_) async => inbox);
  when(() => repository.markRead(any())).thenAnswer((_) async {});
  when(() => repository.markAllRead()).thenAnswer((_) async {});
}

/// 22 December 2026, 12:00 UTC (14:00 Cairo): the fixed "now" of M21 tests.
final testNow = DateTime.utc(2026, 12, 22, 12);

const testOrderId = '3f2b8c1e-6a4d-4e2f-9b7a-1c5d8e9f0a12';

AppNotification testNotification({
  String id = 'n-1',
  NotificationType type = NotificationType.orderStatus,
  String title = 'تحديث طلبك ZB-260042',
  String body = 'طلبك في الطريق',
  String deepLink = '/orders/$testOrderId',
  bool isRead = false,
  DateTime? createdAt,
}) => AppNotification(
  id: id,
  type: type,
  title: title,
  body: body,
  deepLink: deepLink,
  isRead: isRead,
  createdAt: createdAt ?? testNow.subtract(const Duration(minutes: 5)),
);

/// One unread (5 minutes ago) and one read (yesterday) notification.
NotificationsInbox testInbox() => NotificationsInbox(
  items: [
    testNotification(),
    testNotification(
      id: 'n-2',
      title: 'تحديث طلبك ZB-260041',
      body: 'تم تأكيد طلبك',
      isRead: true,
      createdAt: testNow.subtract(const Duration(hours: 26)),
    ),
  ],
  unreadCount: 1,
);
