import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/notifications/domain/notifications.dart';
import 'package:zebda_app/features/notifications/presentation/notifications_screen.dart';
import 'package:zebda_app/features/orders/presentation/order_details_screen.dart';
import 'package:zebda_app/l10n/gen/app_localizations.dart';

import '../../support/notifications_app.dart';
import '../../support/notifications_fakes.dart';
import '../../support/orders_fakes.dart';
import '../../support/pump_app.dart';

/// P4 C4 (M21): list, unread styling, relative times, mark-all, tap ->
/// mark read + allow-listed link, empty/error states, RTL, small screens.
void main() {
  final l10n = lookupAppLocalizations(const Locale('ar'));
  late MockNotificationsRepository notifications;

  setUpAll(() => registerFallbackValue(<String>[]));

  setUp(() {
    notifications = MockNotificationsRepository();
    stubNotifications(notifications, testInbox());
  });

  Finder tile(String id) => find.byKey(Key('notification-$id'));
  Finder inTile(String id, Finder matching) =>
      find.descendant(of: tile(id), matching: matching);

  Future<ProviderContainer> open(WidgetTester tester) => pumpNotificationsApp(
    tester,
    notifications: notifications,
    location: AppRoutes.notifications,
  );

  testWidgets('list: title, body, relative Cairo time; unread styled and '
      'labelled; RTL', (tester) async {
    final semantics = tester.ensureSemantics();
    await open(tester);

    expect(find.text(l10n.notificationsTitle), findsOneWidget);
    expect(inTile('n-1', find.text('تحديث طلبك ZB-260042')), findsOneWidget);
    expect(inTile('n-1', find.text('طلبك في الطريق')), findsOneWidget);
    expect(inTile('n-1', find.text('منذ 5 دقائق')), findsOneWidget);
    expect(inTile('n-2', find.text('أمس')), findsOneWidget);

    final theme = Theme.of(tester.element(tile('n-1')));
    Text title(String id) => tester.widget<Text>(
      inTile(id, find.byKey(const Key('notification-title'))),
    );
    expect(title('n-1').style, theme.textTheme.titleMedium);
    expect(title('n-2').style, theme.textTheme.bodyLarge);
    expect(
      inTile('n-1', find.byKey(const Key('notification-unread-dot'))),
      findsOneWidget,
    );
    expect(
      inTile('n-2', find.byKey(const Key('notification-unread-dot'))),
      findsNothing,
    );
    expect(
      tester.getSemantics(tile('n-1')).label,
      allOf(contains(l10n.notificationUnread), contains('ZB-260042')),
    );
    expect(
      tester.getSemantics(tile('n-2')).label,
      isNot(contains(l10n.notificationUnread)),
    );
    expect(
      inTile('n-1', find.byIcon(Icons.local_shipping_outlined)),
      findsOneWidget,
    );
    expect(Directionality.of(tester.element(tile('n-1'))), TextDirection.rtl);
    semantics.dispose();
  });

  testWidgets('order: as the API sent it (newest first by contract)', (
    tester,
  ) async {
    await open(tester);

    final first = tester.getTopLeft(tile('n-1')).dy;
    final second = tester.getTopLeft(tile('n-2')).dy;
    expect(first, lessThan(second));
  });

  testWidgets('opening M21 refreshes the inbox but marks nothing read', (
    tester,
  ) async {
    final container = await pumpNotificationsApp(
      tester,
      notifications: notifications,
    );
    verify(() => notifications.list()).called(1);

    await tester.tap(find.byKey(const Key('notifications-bell')));
    await tester.pumpAndSettle();

    expect(find.byType(NotificationsScreen), findsOneWidget);
    expect(currentLocation(container), AppRoutes.notifications);
    verify(() => notifications.list()).called(1);
    verifyNever(() => notifications.markRead(any()));
    verifyNever(() => notifications.markAllRead());
  });

  testWidgets('tap an unread item: marks it read, then opens M18 on top', (
    tester,
  ) async {
    final container = await open(tester);
    clearInteractions(notifications);

    await tester.tap(tile('n-1'));
    await tester.pumpAndSettle();

    verify(() => notifications.markRead(['n-1'])).called(1);
    verify(() => notifications.list()).called(1);
    expect(find.byType(OrderDetailsScreen), findsOneWidget);
    expect(currentLocation(container), AppRoutes.orderPath(testOrderId));

    // Back returns to M21.
    container.read(routerProvider).pop();
    await tester.pumpAndSettle();
    expect(find.byType(NotificationsScreen), findsOneWidget);
  });

  testWidgets('tap: navigates once the marking is accepted, while the inbox '
      'reload is still pending (P4 C6, C4 review suggestion 2)', (
    tester,
  ) async {
    final container = await open(tester);
    final reload = Completer<NotificationsInbox>();
    when(() => notifications.list()).thenAnswer((_) => reload.future);

    await tester.tap(tile('n-1'));
    await tester.pumpAndSettle();

    verify(() => notifications.markRead(['n-1'])).called(1);
    expect(reload.isCompleted, isFalse);
    expect(find.byType(OrderDetailsScreen), findsOneWidget);
    expect(currentLocation(container), AppRoutes.orderPath(testOrderId));

    reload.complete(testInbox());
    await tester.pumpAndSettle();
  });

  testWidgets('tap a read item: no marking; opens its link', (tester) async {
    await open(tester);
    clearInteractions(notifications);

    await tester.tap(tile('n-2'));
    await tester.pumpAndSettle();

    verifyNever(() => notifications.markRead(any()));
    expect(find.byType(OrderDetailsScreen), findsOneWidget);
  });

  testWidgets('a failed marking still opens the link', (tester) async {
    when(() => notifications.markRead(any())).thenThrow(const NetworkFailure());
    await open(tester);

    await tester.tap(tile('n-1'));
    await tester.pumpAndSettle();

    expect(find.byType(OrderDetailsScreen), findsOneWidget);
  });

  for (final link in [
    'https://evil.example/orders',
    '/admin',
    '/orders/not-a-uuid',
    '/notifications',
  ]) {
    testWidgets('a link outside the allow-list ($link): marks read, stays', (
      tester,
    ) async {
      stubNotifications(
        notifications,
        NotificationsInbox(
          items: [testNotification(deepLink: link)],
          unreadCount: 1,
        ),
      );
      final container = await open(tester);

      await tester.tap(tile('n-1'));
      await tester.pumpAndSettle();

      verify(() => notifications.markRead(['n-1'])).called(1);
      expect(currentLocation(container), AppRoutes.notifications);
      expect(find.byType(NotificationsScreen), findsOneWidget);
    });
  }

  testWidgets('a tab link (/cart) switches to the tab', (tester) async {
    stubNotifications(
      notifications,
      NotificationsInbox(
        items: [testNotification(deepLink: '/cart', isRead: true)],
        unreadCount: 0,
      ),
    );
    final container = await open(tester);

    await tester.tap(tile('n-1'));
    await tester.pumpAndSettle();

    expect(currentLocation(container), AppRoutes.cart);
  });

  testWidgets('mark-all: only while something is unread; sends {all: true}', (
    tester,
  ) async {
    await open(tester);
    final markAll = find.byKey(const Key('notifications-mark-all'));
    expect(markAll, findsOneWidget);
    expect(find.text(l10n.markAllRead), findsOneWidget);
    expect(tester.getSize(markAll).height, greaterThanOrEqualTo(48));
    when(() => notifications.list()).thenAnswer(
      (_) async => NotificationsInbox(
        items: [
          for (final n in testInbox().items)
            testNotification(id: n.id, isRead: true, createdAt: n.createdAt),
        ],
        unreadCount: 0,
      ),
    );

    await tester.tap(markAll);
    await tester.pumpAndSettle();

    verify(() => notifications.markAllRead()).called(1);
    expect(markAll, findsNothing);
    expect(find.byKey(const Key('notification-unread-dot')), findsNothing);
  });

  testWidgets('mark-all hidden when nothing is unread', (tester) async {
    stubNotifications(
      notifications,
      NotificationsInbox(
        items: [testNotification(isRead: true)],
        unreadCount: 0,
      ),
    );
    await open(tester);

    expect(find.byKey(const Key('notifications-mark-all')), findsNothing);
  });

  testWidgets('a failed mark-all shows the message; the list stays', (
    tester,
  ) async {
    when(() => notifications.markAllRead()).thenThrow(const NetworkFailure());
    await open(tester);

    await tester.tap(find.byKey(const Key('notifications-mark-all')));
    await tester.pumpAndSettle();

    expect(find.text(l10n.errorNetwork), findsOneWidget);
    expect(tile('n-1'), findsOneWidget);
    expect(find.byKey(const Key('notifications-mark-all')), findsOneWidget);
  });

  testWidgets('empty state', (tester) async {
    stubNotifications(
      notifications,
      const NotificationsInbox(items: [], unreadCount: 0),
    );
    await open(tester);

    expect(find.byKey(const Key('notifications-empty')), findsOneWidget);
    expect(find.text(l10n.notificationsEmpty), findsOneWidget);
    expect(find.byKey(const Key('notifications-mark-all')), findsNothing);
  });

  testWidgets('unknown type (domain fallback): generic bell icon', (
    tester,
  ) async {
    stubNotifications(
      notifications,
      NotificationsInbox(
        items: [testNotification(type: NotificationType.unknown)],
        unreadCount: 1,
      ),
    );
    await open(tester);

    expect(
      inTile('n-1', find.byIcon(Icons.notifications_outlined)),
      findsOneWidget,
    );
  });

  testWidgets('error (e.g. an unknown type, D-040): message and retry', (
    tester,
  ) async {
    when(() => notifications.list()).thenThrow(const UnexpectedFailure());
    await open(tester);

    expect(find.text(l10n.errorUnexpected), findsOneWidget);
    expect(find.byKey(const Key('notifications-mark-all')), findsNothing);
    when(() => notifications.list()).thenAnswer((_) async => testInbox());

    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();

    expect(tile('n-1'), findsOneWidget);
  });

  testWidgets('offline: the network message', (tester) async {
    when(() => notifications.list()).thenThrow(const NetworkFailure());
    await open(tester);

    expect(find.text(l10n.errorNetwork), findsOneWidget);
  });

  testWidgets('loading state while the first load runs', (tester) async {
    final pending = Completer<NotificationsInbox>();
    when(() => notifications.list()).thenAnswer((_) => pending.future);
    final container = await pumpNotificationsApp(
      tester,
      notifications: notifications,
      location: AppRoutes.notifications,
      settle: false,
    );

    expect(find.byKey(const Key('notifications-loading')), findsOneWidget);
    pending.complete(testInbox());
    await tester.pumpAndSettle();
    expect(tile('n-1'), findsOneWidget);
    expect(currentLocation(container), AppRoutes.notifications);
  });

  testWidgets('pull to refresh loads again', (tester) async {
    await open(tester);
    clearInteractions(notifications);

    await tester.fling(
      find.byKey(const Key('notifications-list')),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    verify(() => notifications.list()).called(1);
  });

  testWidgets('tiles are at least 48 dp tall', (tester) async {
    await open(tester);

    for (final id in ['n-1', 'n-2']) {
      expect(tester.getSize(tile(id)).height, greaterThanOrEqualTo(48));
    }
  });

  testWidgets('320 dp at text scale 2.0: no overflow', (tester) async {
    useSmallScreenLargeText(tester);
    await open(tester);

    expect(tester.takeException(), isNull);
    expect(tile('n-1'), findsOneWidget);
  });
}
