import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart' show Key;
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/push/push_messaging.dart';
import 'package:zebda_app/features/cart/domain/cart.dart';
import 'package:zebda_app/features/checkout/domain/checkout.dart';
import 'package:zebda_app/features/checkout/presentation/checkout_controller.dart';
import 'package:zebda_app/features/orders/domain/orders.dart';
import 'package:zebda_app/features/orders/presentation/orders_providers.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';

import 'cart_fakes.dart';
import 'fakes.dart';
import 'mocks.dart';
import 'orders_fakes.dart';
import 'pump_app.dart';

class MockCheckoutRepository extends Mock implements CheckoutRepository {}

/// Call once per test file that matches `any()` on a [PlaceOrderInput].
void registerCheckoutFallbacks() => registerFallbackValue(
  const PlaceOrderInput(addressId: 'x', expectedTotal: 0),
);

const testPlacedOrder = PlacedOrder(
  orderId: 'o-1',
  orderNumber: 'ZB-260042',
  total: 7684,
);

/// A quote that can be checked out: one line on sale, two discounts, an
/// applied code, delivery 25 EGP (the 06 §1.2 example without the issue).
CartQuote checkoutQuote({int total = 7684, bool canCheckout = true}) =>
    testQuote(
      lines: [testLine()],
      total: total,
      meetsMinimumOrder: true,
      canCheckout: canCheckout,
    );

/// The default address (second in the list on purpose) and another one.
List<Address> testAddresses() => [
  testAddress(id: 'a-2', label: 'الشغل', isDefault: false),
  testAddress(),
];

/// `key-1`, `key-2`, … in call order.
String Function() sequentialKeys() {
  var count = 0;
  return () => 'key-${++count}';
}

/// Pumps the real app signed in at [location] with [cart] (default: a cart
/// that can be checked out), [addresses] from the profile repository,
/// [checkout] and sequential idempotency keys (real UUID v4 keys with
/// [uuidKeys]); settled.
Future<ProviderContainer> pumpCheckoutAt(
  WidgetTester tester,
  String location, {
  required CheckoutRepository checkout,
  MockCartRepository? cart,
  MockProfileRepository? profile,
  List<Address>? addresses,
  OrdersRepository? orders,
  PushMessaging? push,
  bool uuidKeys = false,
}) async {
  final cartRepository = cart ?? MockCartRepository();
  if (cart == null) {
    stubCart(cartRepository, checkoutQuote());
  }
  final profileRepository = profile ?? MockProfileRepository();
  stubSignedIn(profileRepository);
  if (profile == null) {
    when(() => profileRepository.listAddresses())
        .thenAnswer((_) async => addresses ?? testAddresses());
  }
  final ordersRepository = orders ?? MockOrdersRepository();
  if (orders == null) {
    when(
      () => (ordersRepository as MockOrdersRepository).list(
        page: any(named: 'page'),
        pageSize: any(named: 'pageSize'),
      ),
    ).thenAnswer((_) async => testOrdersPage(const []));
  }
  final container = await pumpZebdaApp(
    tester,
    profileRepository: profileRepository,
    tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
    cartRepository: cartRepository,
    push: push,
    location: location,
    overrides: [
      checkoutRepositoryProvider.overrideWithValue(checkout),
      if (!uuidKeys)
        idempotencyKeyFactoryProvider.overrideWithValue(sequentialKeys()),
      ordersRepositoryProvider.overrideWithValue(ordersRepository),
    ],
  );
  await tester.pumpAndSettle();
  return container;
}

/// From M09 (the cart tab) to M14 with the checkout button.
Future<void> openCheckoutFromCart(WidgetTester tester) async {
  final button = find.byKey(const Key('cart-checkout'));
  await tester.ensureVisible(button);
  await tester.pumpAndSettle();
  await tester.tap(button);
  await tester.pumpAndSettle();
}
