import 'dart:async';
import 'dart:io';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart' show Key;
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/push/push_messaging.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/auth/presentation/login_flow_controller.dart';
import 'package:zebda_app/features/auth/presentation/phone_entry_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/notifications/domain/notifications.dart';
import 'package:zebda_app/features/orders/presentation/order_details_screen.dart';
import 'package:zebda_app/features/orders/presentation/orders_providers.dart';

import '../../support/fake_push_messaging.dart';
import '../../support/fakes.dart';
import '../../support/notifications_app.dart';
import '../../support/notifications_fakes.dart';
import '../../support/orders_fakes.dart';
import '../../support/pump_app.dart';
import '../../support/session_api.dart';

/// P4 C5 (AC 7 push part, AC 9 push part, AC 10, C5-1 / D6): the push
/// coordinator over a fake [PushMessaging] and the real router, auth
/// controller and profile repository (fake HTTP API where requests matter).
void main() {
  const deviceId = 'device-42';
  final orderLink = AppRoutes.orderPath(testOrderId);

  late FakePushMessaging push;
  late SessionApi api;
  late MockOrdersRepository orders;

  setUp(() {
    push = FakePushMessaging(token: 'fcm-1');
    api = SessionApi();
    orders = MockOrdersRepository();
    when(() => orders.get(testOrderId))
        .thenAnswer((_) async => testOrderDetails(id: testOrderId));
  });

  tearDown(() => push.dispose());

  /// The app over [api]; signed in when [signedIn] (stored session).
  Future<ProviderContainer> pumpApp(
    WidgetTester tester, {
    bool signedIn = true,
    MockNotificationsRepository? notifications,
  }) async {
    final container = await pumpZebdaApp(
      tester,
      api: api.adapter,
      tokenStore: signedIn
          ? InMemoryTokenStore(accessToken: 'a', refreshToken: 'r')
          : InMemoryTokenStore(),
      deviceIdStore: FakeDeviceIdStore(deviceId),
      push: push,
      notificationsRepository: notifications,
      overrides: [ordersRepositoryProvider.overrideWithValue(orders)],
    );
    await tester.pumpAndSettle();
    return container;
  }

  LoginFlowController loginFlow(ProviderContainer container) =>
      container.read(loginFlowControllerProvider.notifier);

  /// Runs [action] in the test's fake time (the fake API answers through
  /// Dio, which needs frames and timers), then settles.
  Future<void> drive(
    WidgetTester tester,
    Future<Object?> Function() action,
  ) async {
    var done = false;
    Object? error;
    unawaited(
      action().then<void>(
        (_) => done = true,
        onError: (Object e) {
          error = e;
          done = true;
        },
      ),
    );
    for (var i = 0; i < 100 && !done; i++) {
      await tester.pump(const Duration(milliseconds: 50));
    }
    expect(done, isTrue, reason: 'the action did not complete');
    if (error != null) {
      throw error!;
    }
    await tester.pumpAndSettle();
  }

  Future<void> signInWithOtp(WidgetTester tester, ProviderContainer c) async {
    await drive(tester, () => loginFlow(c).requestOtp('01001234567'));
    await drive(tester, () => loginFlow(c).verify('123456'));
  }

  Future<void> logout(WidgetTester tester, ProviderContainer c) =>
      drive(tester, () => c.read(authControllerProvider.notifier).logout());

  group('token registration (AC 10)', () {
    testWidgets('stored session at start: PUT /me/devices/current once with '
        'the device id, platform and token', (tester) async {
      await pumpApp(tester);

      expect(api.devices, [
        {'deviceId': deviceId, 'platform': 'Android', 'fcmToken': 'fcm-1'},
      ]);
      final put = api.adapter.requests.singleWhere(
        (r) => r.path == SessionApi.devicesPath,
      );
      expect(put.method, 'PUT');
      expect(put.headers['Authorization'], startsWith('Bearer '));
    });

    testWidgets('a guest: no token is read, nothing is registered', (
      tester,
    ) async {
      await pumpApp(tester, signedIn: false);

      expect(api.devices, isEmpty);
      expect(push.calls, isNot(contains('getToken')));
    });

    testWidgets('no token (push unavailable): nothing is registered', (
      tester,
    ) async {
      push.token = null;

      await pumpApp(tester);

      expect(push.calls, contains('getToken'));
      expect(api.devices, isEmpty);
    });

    testWidgets('OTP sign-in: registered with the id sent to /auth/otp/verify '
        '(D6)', (tester) async {
      final container = await pumpApp(tester, signedIn: false);

      await signInWithOtp(tester, container);

      final verify = api.bodiesTo('/api/v1/auth/otp/verify').single;
      expect(verify['deviceId'], deviceId);
      expect(api.devices.single['deviceId'], verify['deviceId']);
      expect(api.devices.single['fcmToken'], 'fcm-1');
    });

    testWidgets('password sign-in: registered with the id sent to '
        '/auth/password/login (D6)', (tester) async {
      final container = await pumpApp(tester, signedIn: false);

      await drive(tester, () => loginFlow(container).checkPhone('01001234567'));
      await drive(tester, () => loginFlow(container).passwordLogin('secret-1'));

      final login = api.bodiesTo('/api/v1/auth/password/login').single;
      expect(login['deviceId'], deviceId);
      expect(api.devices.single['deviceId'], login['deviceId']);
    });

    testWidgets('token refresh while signed in registers the new token; '
        'after logout a refresh registers nothing', (tester) async {
      final container = await pumpApp(tester);

      push.tokenRefreshes.add('fcm-2');
      await tester.pumpAndSettle();
      expect(api.devices.map((d) => d['fcmToken']), ['fcm-1', 'fcm-2']);

      await logout(tester, container);
      expect(push.deleteTokenCalls, 1);
      push.tokenRefreshes.add('fcm-3');
      await tester.pumpAndSettle();

      expect(api.devices, hasLength(2));
    });

    testWidgets('sign out, then sign in again: registered again', (
      tester,
    ) async {
      final container = await pumpApp(tester);
      await logout(tester, container);
      push.token = 'fcm-new';

      await signInWithOtp(tester, container);

      expect(api.devices.map((d) => d['fcmToken']), ['fcm-1', 'fcm-new']);
    });

    testWidgets('a failed registration is silent', (tester) async {
      final failing = SessionApi();
      api = failing;
      final container = await pumpZebdaApp(
        tester,
        api: FakeHttpClientAdapter((options) {
          if (options.path == SessionApi.devicesPath) {
            return SessionApi.problem(500, 'common.unexpected', 'خطأ');
          }
          return failing.adapter.handler(options);
        }),
        tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
        push: push,
      );
      await tester.pumpAndSettle();

      expect(tester.takeException(), isNull);
      expect(find.byType(HomeScreen), findsOneWidget);
      expect(container.read(authControllerProvider), isA<Authenticated>());
    });
  });

  group('foreground message (AC 7, inbox)', () {
    late MockNotificationsRepository notifications;

    setUp(() {
      notifications = MockNotificationsRepository();
      stubNotifications(notifications, testInbox());
    });

    testWidgets('for the order open in M18: M18 reloads and the inbox '
        'refreshes', (tester) async {
      await pumpNotificationsApp(
        tester,
        notifications: notifications,
        location: orderLink,
        orders: orders,
        push: push,
      );
      expect(find.byType(OrderDetailsScreen), findsOneWidget);
      clearInteractions(orders);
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

      push.foregroundMessages.add(PushMessage(deepLink: orderLink));
      await tester.pumpAndSettle();

      verify(() => orders.get(testOrderId)).called(1);
      verify(() => notifications.list()).called(1);
      expect(find.byType(OrderDetailsScreen), findsOneWidget);
    });

    testWidgets('the badge refreshes on Home', (tester) async {
      await pumpNotificationsApp(
        tester,
        notifications: notifications,
        push: push,
      );
      when(() => notifications.list()).thenAnswer(
        (_) async => NotificationsInbox(
          items: [
            testNotification(),
            testNotification(id: 'n-3'),
          ],
          unreadCount: 2,
        ),
      );

      push.foregroundMessages.add(const PushMessage(deepLink: '/orders'));
      await tester.pumpAndSettle();

      expect(
        find.descendant(
          of: find.byKey(const Key('notifications-bell')),
          matching: find.text('2'),
        ),
        findsOneWidget,
      );
      verifyNever(() => orders.get(any()));
    });

    testWidgets('a link outside the allow-list reloads no order', (
      tester,
    ) async {
      await pumpNotificationsApp(
        tester,
        notifications: notifications,
        location: orderLink,
        orders: orders,
        push: push,
      );
      clearInteractions(orders);

      push.foregroundMessages.add(PushMessage(deepLink: '$orderLink/placed'));
      await tester.pumpAndSettle();

      verifyNever(() => orders.get(any()));
    });

    testWidgets('a guest: nothing is loaded', (tester) async {
      await pumpZebdaApp(
        tester,
        push: push,
        notificationsRepository: notifications,
      );
      await tester.pumpAndSettle();

      push.foregroundMessages.add(PushMessage(deepLink: orderLink));
      await tester.pumpAndSettle();

      verifyNever(() => notifications.list());
    });
  });

  group('tapped message (AC 9, router)', () {
    testWidgets('signed in: /orders/{id} pushes M18 over the current page', (
      tester,
    ) async {
      final container = await pumpApp(tester);

      push.openedMessages.add(PushMessage(deepLink: orderLink));
      await tester.pumpAndSettle();

      expect(find.byType(OrderDetailsScreen), findsOneWidget);
      expect(currentLocation(container), orderLink);
      container.read(routerProvider).pop();
      await tester.pumpAndSettle();
      expect(find.byType(HomeScreen), findsOneWidget);
    });

    testWidgets('a tab link switches to the tab', (tester) async {
      final container = await pumpApp(tester);

      push.openedMessages.add(const PushMessage(deepLink: '/cart'));
      await tester.pumpAndSettle();

      expect(currentLocation(container), AppRoutes.cart);
    });

    for (final link in [
      null,
      'https://evil.example/orders',
      '/admin',
      '/orders/not-a-uuid',
      '/orders/$testOrderId/placed',
    ]) {
      testWidgets('a link outside the allow-list ($link) opens nothing', (
        tester,
      ) async {
        final container = await pumpApp(tester);

        push.openedMessages.add(PushMessage(deepLink: link));
        await tester.pumpAndSettle();

        expect(currentLocation(container), AppRoutes.home);
        verifyNever(() => orders.get(any()));
      });
    }

    testWidgets('after a logout in the same run: M02 with from, then M18 '
        'after sign-in', (tester) async {
      final container = await pumpApp(tester);
      await logout(tester, container);
      expect(currentLocation(container), AppRoutes.home);

      push.openedMessages.add(PushMessage(deepLink: orderLink));
      await tester.pumpAndSettle();

      expect(
        currentLocation(container),
        AppRoutes.withFrom(AppRoutes.login, orderLink),
      );
      expect(find.byType(PhoneEntryScreen), findsOneWidget);

      await signInWithOtp(tester, container);

      expect(currentLocation(container), orderLink);
      expect(find.byType(OrderDetailsScreen), findsOneWidget);
    });

    testWidgets('a guest-open tab link as a guest opens it directly', (
      tester,
    ) async {
      final container = await pumpApp(tester, signedIn: false);
      container.read(routerProvider).go(AppRoutes.categories);
      await tester.pumpAndSettle();

      push.openedMessages.add(const PushMessage(deepLink: '/home'));
      await tester.pumpAndSettle();

      expect(currentLocation(container), AppRoutes.home);
    });
  });

  group('launching (initial) message', () {
    testWidgets('signed in: opens M18 once after the splash', (tester) async {
      push.initialMessage = PushMessage(deepLink: orderLink);

      final container = await pumpApp(tester);

      expect(currentLocation(container), orderLink);
      expect(find.byType(OrderDetailsScreen), findsOneWidget);
      expect(push.calls.where((c) => c == 'getInitialMessage'), hasLength(1));

      container.read(routerProvider).go(AppRoutes.home);
      await tester.pumpAndSettle();
      expect(currentLocation(container), AppRoutes.home);
      verify(() => orders.get(testOrderId)).called(1);
    });

    testWidgets('signed out: M02 with from', (tester) async {
      push.initialMessage = PushMessage(deepLink: orderLink);

      final container = await pumpApp(tester, signedIn: false);

      expect(
        currentLocation(container),
        AppRoutes.withFrom(AppRoutes.login, orderLink),
      );
    });

    testWidgets('opened only once across later auth changes: guest cold '
        'start -> M02, OTP sign-in -> M18 once, not pushed again (P4 C6, C5 '
        'review suggestion 5)', (tester) async {
      push.initialMessage = PushMessage(deepLink: orderLink);
      final container = await pumpApp(tester, signedIn: false);
      expect(
        currentLocation(container),
        AppRoutes.withFrom(AppRoutes.login, orderLink),
      );

      await signInWithOtp(tester, container);

      expect(currentLocation(container), orderLink);
      expect(
        find.byType(OrderDetailsScreen, skipOffstage: false),
        findsOneWidget,
      );
      verify(() => orders.get(testOrderId)).called(1);

      // More auth transitions (profile update, sign-out, sign-in again):
      // the launching message never opens again.
      final auth = container.read(authControllerProvider.notifier);
      container.read(routerProvider).go(AppRoutes.home);
      await tester.pumpAndSettle();
      await logout(tester, container);
      await signInWithOtp(tester, container);
      auth.passwordSaved();
      await tester.pumpAndSettle();

      expect(currentLocation(container), AppRoutes.home);
      expect(
        find.byType(OrderDetailsScreen, skipOffstage: false),
        findsNothing,
      );
      verifyNever(() => orders.get(any()));
      expect(push.calls.where((c) => c == 'getInitialMessage'), hasLength(1));
    });

    testWidgets('a link outside the allow-list: Home as usual', (tester) async {
      push.initialMessage = const PushMessage(deepLink: '//evil/orders');

      final container = await pumpApp(tester);

      expect(currentLocation(container), AppRoutes.home);
    });
  });

  test('C5-1 (D6): the device id has one source: only the sign-in calls '
      'and the push coordinator read it, only its store creates it', () {
    final readers = <String>{};
    final keyUsers = <String>{};
    for (final entity in Directory('lib').listSync(recursive: true)) {
      final path = entity.path.replaceAll(r'\', '/');
      if (entity is! File ||
          !path.endsWith('.dart') ||
          path.endsWith('.g.dart')) {
        continue;
      }
      final source = entity.readAsStringSync();
      if (source.contains('getOrCreate(')) {
        readers.add(path);
      }
      if (source.contains('zebda.deviceId')) {
        keyUsers.add(path);
      }
    }

    expect(readers, {
      'lib/core/storage/device_id_store.dart',
      'lib/features/auth/data/token_refresher.dart',
      'lib/features/auth/presentation/login_flow_controller.dart',
      'lib/app/push/push_coordinator.dart',
    });
    expect(keyUsers, {'lib/core/storage/device_id_store.dart'});
  });
}
