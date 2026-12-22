import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/notifications/domain/notifications.dart';
import 'package:zebda_app/features/notifications/presentation/notifications_screen.dart';
import 'package:zebda_app/l10n/gen/app_localizations.dart';

import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/notifications_app.dart';
import '../../support/notifications_fakes.dart';
import '../../support/pump_app.dart';

/// P4 C4 (M05 bell): the API's `unreadCount` as an M3 badge, hidden at 0
/// and on error; no bell and no inbox request without a customer session
/// (D4); opens M21; the inbox refreshes on app resume.
void main() {
  final l10n = lookupAppLocalizations(const Locale('ar'));
  late MockNotificationsRepository notifications;

  setUp(() {
    notifications = MockNotificationsRepository();
    stubNotifications(notifications, testInbox());
  });

  final bell = find.byKey(const Key('notifications-bell'));
  Badge badge(WidgetTester tester) =>
      tester.widget<Badge>(find.byKey(const Key('notifications-badge')));

  testWidgets('a customer: the bell in the Home app bar with the unread '
      'count; labelled, 48 dp', (tester) async {
    final semantics = tester.ensureSemantics();
    await pumpNotificationsApp(tester, notifications: notifications);

    expect(
      find.descendant(of: find.byType(HomeScreen), matching: bell),
      findsOneWidget,
    );
    expect(badge(tester).isLabelVisible, isTrue);
    expect(find.descendant(of: bell, matching: find.text('1')), findsOneWidget);
    expect(tester.getSize(bell).width, greaterThanOrEqualTo(48));
    expect(tester.getSize(bell).height, greaterThanOrEqualTo(48));
    expect(tester.getSemantics(bell).tooltip, l10n.notificationsTitle);
    semantics.dispose();
  });

  testWidgets('a large count is shown as the API sends it', (tester) async {
    stubNotifications(
      notifications,
      NotificationsInbox(items: [testNotification()], unreadCount: 7),
    );
    await pumpNotificationsApp(tester, notifications: notifications);

    expect(find.descendant(of: bell, matching: find.text('7')), findsOneWidget);
  });

  testWidgets('no unread: the bell without a badge', (tester) async {
    stubNotifications(
      notifications,
      NotificationsInbox(
        items: [testNotification(isRead: true)],
        unreadCount: 0,
      ),
    );
    await pumpNotificationsApp(tester, notifications: notifications);

    expect(bell, findsOneWidget);
    expect(badge(tester).isLabelVisible, isFalse);
  });

  testWidgets('inbox error: the bell without a badge', (tester) async {
    when(() => notifications.list()).thenThrow(const UnexpectedFailure());
    await pumpNotificationsApp(tester, notifications: notifications);

    expect(bell, findsOneWidget);
    expect(badge(tester).isLabelVisible, isFalse);
  });

  testWidgets('tap opens M21 on top of Home', (tester) async {
    final container = await pumpNotificationsApp(
      tester,
      notifications: notifications,
    );

    await tester.tap(bell);
    await tester.pumpAndSettle();

    expect(find.byType(NotificationsScreen), findsOneWidget);
    expect(currentLocation(container), AppRoutes.notifications);
    container.read(routerProvider).pop();
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('a guest: no bell, no inbox request', (tester) async {
    await pumpZebdaApp(tester, notificationsRepository: notifications);
    await tester.pumpAndSettle();

    expect(find.byType(HomeScreen), findsOneWidget);
    expect(bell, findsNothing);
    verifyNever(() => notifications.list());
  });

  for (final (name, me) in [
    ('an incomplete profile', testMe(fullName: null)),
    ('no password yet', testMe(passwordSet: false)),
  ]) {
    testWidgets('$name: no inbox request', (tester) async {
      final profile = MockProfileRepository();
      stubSignedIn(profile, me: me);
      await pumpZebdaApp(
        tester,
        profileRepository: profile,
        tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
        notificationsRepository: notifications,
      );
      await tester.pumpAndSettle();

      expect(bell, findsNothing);
      verifyNever(() => notifications.list());
    });
  }

  group('app resume', () {
    Future<void> background(WidgetTester tester) async {
      for (final state in [
        AppLifecycleState.inactive,
        AppLifecycleState.hidden,
        AppLifecycleState.paused,
      ]) {
        tester.binding.handleAppLifecycleStateChanged(state);
      }
      await tester.pump();
    }

    Future<void> resume(WidgetTester tester) async {
      for (final state in [
        AppLifecycleState.hidden,
        AppLifecycleState.inactive,
        AppLifecycleState.resumed,
      ]) {
        tester.binding.handleAppLifecycleStateChanged(state);
      }
      await tester.pumpAndSettle();
    }

    testWidgets('a customer: the inbox (and badge) refresh', (tester) async {
      await pumpNotificationsApp(tester, notifications: notifications);
      clearInteractions(notifications);
      when(() => notifications.list()).thenAnswer(
        (_) async => NotificationsInbox(
          items: [
            testNotification(),
            testNotification(id: 'n-3'),
          ],
          unreadCount: 2,
        ),
      );

      await background(tester);
      await resume(tester);

      verify(() => notifications.list()).called(1);
      expect(
        find.descendant(of: bell, matching: find.text('2')),
        findsOneWidget,
      );
    });

    testWidgets('a guest: nothing is requested', (tester) async {
      await pumpZebdaApp(tester, notificationsRepository: notifications);
      await tester.pumpAndSettle();

      await background(tester);
      await resume(tester);

      verifyNever(() => notifications.list());
    });
  });
}
