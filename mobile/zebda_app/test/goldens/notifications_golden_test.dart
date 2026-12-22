@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import '../support/notifications_app.dart';
import '../support/notifications_fakes.dart';
import 'catalog_golden_support.dart';

/// P4 C4 (M21): one unread and one read notification, fixed clock
/// (390×844, Cairo font, fake data).
void main() {
  testWidgets('notifications', (tester) async {
    phoneSurface(tester);
    final notifications = MockNotificationsRepository();
    stubNotifications(notifications, testInbox());

    // Opened from the Home bell, as customers reach it (back arrow).
    await pumpNotificationsApp(tester, notifications: notifications);
    await tester.tap(find.byKey(const Key('notifications-bell')));
    await tester.pumpAndSettle();
    await precacheTestImages(tester);

    expect(find.byKey(const Key('notification-n-1')), findsOneWidget);
    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('notifications.png'),
    );
  });
}
