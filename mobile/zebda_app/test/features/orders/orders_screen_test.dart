import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/ui/zebda_network_image.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/orders/domain/orders.dart';
import 'package:zebda_app/features/orders/presentation/order_details_screen.dart';

import '../../support/orders_fakes.dart';
import '../../support/pump_app.dart';

/// AC 7 / AC 13 (M17): cards, paging, retry, refresh, empty and error
/// states, RTL, 320 dp at text scale 2.0.
void main() {
  late MockOrdersRepository orders;

  setUp(() => orders = MockOrdersRepository());

  void stubPage(int page, Future<OrdersPage> Function() answer) {
    when(() => orders.list(page: page, pageSize: 20))
        .thenAnswer((_) => answer());
  }

  Finder inCard(String id, Finder matching) => find.descendant(
    of: find.byKey(Key('order-card-$id')),
    matching: matching,
  );

  testWidgets('card: number (LTR), Cairo date, status chip, product count, '
      'total; RTL', (tester) async {
    stubPage(
      1,
      () async => testOrdersPage([
        testOrderSummary(itemCount: 3, imageUrl: '/api/v1/images/i-1/thumb'),
      ]),
    );

    await pumpOrdersAt(tester, AppRoutes.orders, orders: orders);

    expect(find.text('طلباتي'), findsOneWidget);
    final number = tester.widget<Text>(
      inCard('o-1', find.byKey(const Key('order-number'))),
    );
    expect(number.data, 'ZB-260001');
    expect(number.textDirection, TextDirection.ltr);
    expect(inCard('o-1', find.text('22 ديسمبر 2026')), findsOneWidget);
    expect(
      inCard('o-1', find.byKey(const Key('order-status-pending'))),
      findsOneWidget,
    );
    expect(inCard('o-1', find.text('في انتظار التأكيد')), findsOneWidget);
    expect(inCard('o-1', find.byIcon(Icons.schedule)), findsOneWidget);
    expect(inCard('o-1', find.text('3 منتجات')), findsOneWidget);
    expect(inCard('o-1', find.text('125.50 ج.م')), findsOneWidget);
    expect(
      Directionality.of(
        tester.element(find.byKey(const Key('order-card-o-1'))),
      ),
      TextDirection.rtl,
    );
    expect(
      tester.getSemantics(find.byKey(const Key('order-card-o-1'))).label,
      contains('ZB-260001'),
    );
  });

  testWidgets('imageUrl null -> placeholder', (tester) async {
    stubPage(1, () async => testOrdersPage([testOrderSummary()]));

    await pumpOrdersAt(tester, AppRoutes.orders, orders: orders);

    expect(inCard('o-1', find.byType(ImagePlaceholder)), findsOneWidget);
  });

  testWidgets('every status renders its chip (icon + text)', (tester) async {
    tester.view
      ..physicalSize = const Size(390, 3000)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
    final statuses = OrderStatus.values
        .where((s) => s != OrderStatus.unknown)
        .toList();
    stubPage(
      1,
      () async => testOrdersPage([
        for (final (i, s) in statuses.indexed)
          testOrderSummary(id: 'o-$i', status: s),
      ]),
    );

    await pumpOrdersAt(tester, AppRoutes.orders, orders: orders);

    for (final s in statuses) {
      expect(find.byKey(Key('order-status-${s.name}')), findsOneWidget);
    }
  });

  testWidgets('scrolling near the end loads page 2; a failed page shows a '
      'retry that loads it', (tester) async {
    var page2Calls = 0;
    stubPage(
      1,
      () async => testOrdersPage(testOrderSummaries(20), totalCount: 22),
    );
    stubPage(2, () async {
      page2Calls++;
      if (page2Calls == 1) {
        throw const NetworkFailure();
      }
      return testOrdersPage(
        testOrderSummaries(2, start: 21),
        page: 2,
        totalCount: 22,
      );
    });

    await pumpOrdersAt(tester, AppRoutes.orders, orders: orders);
    await tester.drag(
      find.byKey(const Key('orders-scroll')),
      const Offset(0, -3000),
    );
    await tester.pumpAndSettle();
    await tester.drag(
      find.byKey(const Key('orders-scroll')),
      const Offset(0, -3000),
    );
    await tester.pumpAndSettle();

    expect(page2Calls, 1);
    expect(find.byKey(const Key('orders-load-more-error')), findsOneWidget);

    await tester.tap(find.byKey(const Key('orders-load-more-retry')));
    await tester.pumpAndSettle();
    await tester.drag(
      find.byKey(const Key('orders-scroll')),
      const Offset(0, -3000),
    );
    await tester.pumpAndSettle();

    expect(page2Calls, 2);
    expect(find.byKey(const Key('order-card-o-22')), findsOneWidget);
    expect(find.byKey(const Key('orders-load-more-error')), findsNothing);
  });

  testWidgets('pull-to-refresh reloads page 1', (tester) async {
    var calls = 0;
    stubPage(1, () async {
      calls++;
      return testOrdersPage(
        calls == 1
            ? [testOrderSummary()]
            : [testOrderSummary(status: OrderStatus.confirmed)],
      );
    });

    await pumpOrdersAt(tester, AppRoutes.orders, orders: orders);
    await tester.fling(
      find.byKey(const Key('orders-scroll')),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    expect(calls, 2);
    expect(find.byKey(const Key('order-status-confirmed')), findsOneWidget);
  });

  testWidgets('empty: message and «تصفح المنتجات» goes Home', (tester) async {
    stubPage(1, () async => testOrdersPage(const []));

    final container = await pumpOrdersAt(
      tester,
      AppRoutes.orders,
      orders: orders,
    );

    expect(find.text('لسه ما طلبتش حاجة'), findsOneWidget);
    await tester.tap(find.byKey(const Key('orders-browse')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), AppRoutes.home);
    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('error (e.g. an unknown status on the wire -> '
      'UnexpectedFailure): message and retry, no crash (C2-1)', (tester) async {
    var calls = 0;
    stubPage(1, () async {
      calls++;
      if (calls == 1) {
        throw const UnexpectedFailure();
      }
      return testOrdersPage([testOrderSummary()]);
    });

    await pumpOrdersAt(tester, AppRoutes.orders, orders: orders);

    expect(find.byKey(const Key('error-message')), findsOneWidget);
    expect(tester.takeException(), isNull);
    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('order-card-o-1')), findsOneWidget);
  });

  testWidgets('loading state while page 1 is on its way', (tester) async {
    final page = Completer<OrdersPage>();
    stubPage(1, () => page.future);

    await pumpOrdersAt(tester, AppRoutes.orders, orders: orders, settle: false);

    expect(find.byKey(const Key('orders-loading')), findsOneWidget);
    page.complete(testOrdersPage([testOrderSummary()]));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('order-card-o-1')), findsOneWidget);
  });

  testWidgets('tap opens M18 (pushed; back returns to M17)', (tester) async {
    stubPage(1, () async => testOrdersPage([testOrderSummary()]));
    when(() => orders.get('o-1')).thenAnswer((_) async => testOrderDetails());

    final container = await pumpOrdersAt(
      tester,
      AppRoutes.orders,
      orders: orders,
    );
    await tester.tap(find.byKey(const Key('order-card-o-1')));
    await tester.pumpAndSettle();

    expect(find.byType(OrderDetailsScreen), findsOneWidget);
    expect(currentLocation(container), '/orders/o-1');
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('order-card-o-1')), findsOneWidget);
  });

  testWidgets('M17 -> M18 -> cancel -> back: the card shows «ملغي» '
      '(C2 rework 1)', (tester) async {
    var cancelled = false;
    stubPage(
      1,
      () async => testOrdersPage([
        testOrderSummary(
          status: cancelled ? OrderStatus.cancelled : OrderStatus.pending,
        ),
      ]),
    );
    when(() => orders.get('o-1')).thenAnswer(
      (_) async => cancelled
          ? testOrderDetails(
              status: OrderStatus.cancelled,
              cancellationReason: 'غيرت رأيي',
            )
          : testOrderDetails(status: OrderStatus.pending, canCancel: true),
    );
    when(() => orders.cancel('o-1', 'غيرت رأيي')).thenAnswer((_) async {
      cancelled = true;
    });

    await pumpOrdersAt(tester, AppRoutes.orders, orders: orders);
    expect(
      inCard('o-1', find.byKey(const Key('order-status-pending'))),
      findsOneWidget,
    );
    await tester.tap(find.byKey(const Key('order-card-o-1')));
    await tester.pumpAndSettle();
    await tester.scrollUntilVisible(
      find.byKey(const Key('order-cancel')),
      200,
      scrollable: find.descendant(
        of: find.byKey(const Key('order-details')),
        matching: find.byType(Scrollable),
      ),
    );
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('order-cancel')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('cancel-reason-changedMind')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('cancel-confirm')));
    await tester.pumpAndSettle();
    verify(() => orders.cancel('o-1', 'غيرت رأيي')).called(1);

    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();

    expect(find.byType(OrderDetailsScreen), findsNothing);
    expect(
      inCard('o-1', find.byKey(const Key('order-status-cancelled'))),
      findsOneWidget,
    );
    expect(inCard('o-1', find.text('ملغي')), findsOneWidget);
    expect(
      inCard('o-1', find.byKey(const Key('order-status-pending'))),
      findsNothing,
    );
  });

  testWidgets('cards meet the 48 dp and labelled tap target guidelines', (
    tester,
  ) async {
    stubPage(1, () async => testOrdersPage(testOrderSummaries(2)));

    await pumpOrdersAt(tester, AppRoutes.orders, orders: orders);

    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
  });

  testWidgets('no overflow at 320 dp and text scale 2.0 (AC 13)', (
    tester,
  ) async {
    useSmallScreenLargeText(tester);
    stubPage(
      1,
      () async => testOrdersPage([
        for (final (i, s) in OrderStatus.values.indexed)
          testOrderSummary(
            id: 'o-$i',
            status: s,
            itemCount: 12,
            total: 123456789,
          ),
      ]),
    );

    await pumpOrdersAt(tester, AppRoutes.orders, orders: orders);
    for (var i = 0; i < 6; i++) {
      await tester.drag(
        find.byKey(const Key('orders-scroll')),
        const Offset(0, -500),
      );
      await tester.pumpAndSettle();
    }

    expect(tester.takeException(), isNull);
  });
}
