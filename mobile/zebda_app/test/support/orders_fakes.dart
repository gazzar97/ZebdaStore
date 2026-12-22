import 'dart:ui';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/features/orders/domain/orders.dart';
import 'package:zebda_app/features/orders/presentation/orders_providers.dart';

import 'fakes.dart';
import 'mocks.dart';
import 'pump_app.dart';

class MockOrdersRepository extends Mock implements OrdersRepository {}

OrderSummary testOrderSummary({
  String id = 'o-1',
  String orderNumber = 'ZB-260001',
  OrderStatus status = OrderStatus.pending,
  int itemCount = 3,
  int total = 12550,
  String? imageUrl,
}) => OrderSummary(
  id: id,
  orderNumber: orderNumber,
  status: status,
  // 22 December 2026, 10:00 UTC = 12:00 Cairo.
  placedAt: DateTime.utc(2026, 12, 22, 10),
  total: total,
  itemCount: itemCount,
  imageUrl: imageUrl,
);

/// [count] summaries `o-<start>` … with numbers `ZB-<260000 + i>`.
List<OrderSummary> testOrderSummaries(int count, {int start = 1}) => [
  for (var i = start; i < start + count; i++)
    testOrderSummary(id: 'o-$i', orderNumber: 'ZB-${260000 + i}'),
];

OrdersPage testOrdersPage(
  List<OrderSummary> items, {
  int page = 1,
  int? totalCount,
}) => OrdersPage(
  items: items,
  page: page,
  pageSize: 20,
  totalCount: totalCount ?? items.length,
);

const testOrderAddress = OrderAddress(
  label: 'البيت',
  governorate: 'القاهرة',
  cityArea: 'مدينة نصر',
  street: 'شارع عباس العقاد',
  building: '12',
  floor: '3',
  apartment: '7',
  landmark: 'جنب الصيدلية',
);

/// Timeline entries up to and including [status] on the happy path, one
/// hour apart from the placed time.
List<TimelineStep> testTimeline(List<OrderStatus> statuses) => [
  for (final (i, status) in statuses.indexed)
    TimelineStep(status: status, at: DateTime.utc(2026, 12, 22, 10 + i, 5)),
];

OrderDetails testOrderDetails({
  String id = 'o-1',
  OrderStatus status = OrderStatus.outForDelivery,
  List<TimelineStep>? timeline,
  bool canCancel = false,
  String? cancellationReason,
  List<OrderLine>? items,
  List<OrderDiscountLine>? discounts,
  int deliveryFee = 2500,
  String? notes = 'اتصل قبل ما توصل',
  OrderAddress address = testOrderAddress,
}) => OrderDetails(
  id: id,
  orderNumber: 'ZB-260001',
  status: status,
  placedAt: DateTime.utc(2026, 12, 22, 10),
  items:
      items ??
      const [
        OrderLine(
          variantId: 'v-1',
          productId: 'p-1',
          productName: 'لبن كامل الدسم',
          variantName: '١ لتر',
          quantity: 2,
          unitPrice: 3500,
          unitSalePrice: 3200,
          lineSubtotal: 6400,
        ),
        OrderLine(
          variantId: 'v-2',
          productId: 'p-2',
          productName: 'جبنة بيضاء',
          variantName: '٢٥٠ جم',
          imageUrl: '/api/v1/images/i-2/thumb',
          quantity: 1,
          unitPrice: 4500,
          lineSubtotal: 4500,
        ),
      ],
  discounts:
      discounts ??
      const [
        OrderDiscountLine(
          source: OrderDiscountSource.promoCode,
          label: 'كود الخصم ZEBDA10',
          amount: 1090,
        ),
      ],
  subtotal: 10900,
  discountTotal: 1090,
  creditApplied: 0,
  deliveryFee: deliveryFee,
  total: 12310,
  promoCode: 'ZEBDA10',
  notes: notes,
  deliveryAddress: address,
  timeline:
      timeline ??
      testTimeline(const [
        OrderStatus.pending,
        OrderStatus.confirmed,
        OrderStatus.preparing,
        OrderStatus.outForDelivery,
      ]),
  canCancel: canCancel,
  cancellationReason: cancellationReason,
);

/// Pumps the real app signed in (complete profile) at [location] with
/// [orders] as the orders repository, settled unless [settle] is false.
Future<ProviderContainer> pumpOrdersAt(
  WidgetTester tester,
  String location, {
  required OrdersRepository orders,
  bool settle = true,
}) async {
  final profile = MockProfileRepository();
  stubSignedIn(profile);
  when(() => profile.listAddresses()).thenAnswer((_) async => const []);
  final container = await pumpZebdaApp(
    tester,
    profileRepository: profile,
    tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
    location: location,
    overrides: [ordersRepositoryProvider.overrideWithValue(orders)],
  );
  if (settle) {
    await tester.pumpAndSettle();
  } else {
    await tester.pump();
  }
  return container;
}

/// 320 dp wide, text scale 2.0 (AC 13); reset after the test.
void useSmallScreenLargeText(WidgetTester tester) {
  tester.view
    ..physicalSize = const Size(320, 640)
    ..devicePixelRatio = 1.0;
  tester.platformDispatcher.textScaleFactorTestValue = 2;
  addTearDown(tester.view.reset);
  addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
}
