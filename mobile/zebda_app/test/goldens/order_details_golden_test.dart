@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';

import '../support/orders_fakes.dart';
import 'catalog_golden_support.dart';

/// P4 AC 14 (C2): M18 for an `OutForDelivery` order with one discount
/// (390×844, Cairo font, fake data).
void main() {
  testWidgets('order_details', (tester) async {
    phoneSurface(tester);
    final orders = MockOrdersRepository();
    when(() => orders.get('o-1')).thenAnswer((_) async => testOrderDetails());

    await pumpOrdersAt(tester, AppRoutes.orderPath('o-1'), orders: orders);
    await precacheTestImages(tester);

    expect(find.byKey(const Key('order-timeline')), findsOneWidget);
    await expectLater(
      find.byType(MaterialApp),
      matchesGoldenFile('order_details.png'),
    );
  });
}
