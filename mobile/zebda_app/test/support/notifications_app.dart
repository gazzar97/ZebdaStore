import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/push/push_messaging.dart';

import 'package:zebda_app/core/time/clock.dart';
import 'package:zebda_app/features/orders/domain/orders.dart';
import 'package:zebda_app/features/orders/presentation/orders_providers.dart';

import 'fakes.dart';
import 'mocks.dart';
import 'notifications_fakes.dart';
import 'orders_fakes.dart';
import 'pump_app.dart';

/// Pumps the app signed in as a customer with [notifications], the fixed
/// [testNow] clock and [orders] (default: details of [testOrderId]). Goes
/// to [location] when given (else stays on Home) and settles unless
/// [settle] is false (one frame then).
Future<ProviderContainer> pumpNotificationsApp(
  WidgetTester tester, {
  required MockNotificationsRepository notifications,
  String? location,
  OrdersRepository? orders,
  bool settle = true,
  PushMessaging? push,
}) async {
  final profile = MockProfileRepository();
  stubSignedIn(profile);
  when(() => profile.listAddresses()).thenAnswer((_) async => const []);
  final container = await pumpZebdaApp(
    tester,
    profileRepository: profile,
    tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
    notificationsRepository: notifications,
    location: location,
    push: push,
    overrides: [
      clockProvider.overrideWithValue(() => testNow),
      ordersRepositoryProvider.overrideWithValue(
        orders ?? _detailsOfTestOrder(),
      ),
    ],
  );
  if (settle) {
    await tester.pumpAndSettle();
  } else {
    await tester.pump();
  }
  return container;
}

MockOrdersRepository _detailsOfTestOrder() {
  final orders = MockOrdersRepository();
  when(() => orders.get(testOrderId))
      .thenAnswer((_) async => testOrderDetails(id: testOrderId));
  return orders;
}
