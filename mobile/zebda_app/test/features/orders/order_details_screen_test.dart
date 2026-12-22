import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/orders/domain/orders.dart';

import '../../support/orders_fakes.dart';
import '../../support/pump_app.dart';

/// AC 7 / AC 13 (M18): header, timeline variants, items, discounts as
/// negatives, totals, address, notes, cancel flow, not-found and error
/// states, 320 dp at text scale 2.0.
void main() {
  late MockOrdersRepository orders;
  final path = AppRoutes.orderPath('o-1');

  setUp(() => orders = MockOrdersRepository());

  void stubOrder(OrderDetails Function() answer) =>
      when(() => orders.get('o-1')).thenAnswer((_) async => answer());

  Future<void> tall(WidgetTester tester) async {
    tester.view
      ..physicalSize = const Size(390, 2600)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
  }

  Finder inStep(OrderStatus status, Finder matching) => find.descendant(
    of: find.byKey(Key('timeline-${status.name}')),
    matching: matching,
  );

  testWidgets('OutForDelivery: header, timeline with Cairo times, items, '
      'negative discount, totals, address, notes; no cancel', (tester) async {
    await tall(tester);
    stubOrder(testOrderDetails);

    await pumpOrdersAt(tester, path, orders: orders);

    expect(find.text('تفاصيل الطلب'), findsOneWidget);
    expect(
      find.text('طلب رقم \u2066ZB-260001\u2069'),
      findsOneWidget,
      reason: 'order number as an LTR island',
    );
    expect(find.text('اتطلب يوم 22 ديسمبر 2026'), findsOneWidget);
    expect(
      find.descendant(
        of: find.byKey(const Key('order-header')),
        matching: find.byKey(const Key('order-status-outForDelivery')),
      ),
      findsOneWidget,
    );
    // Timeline: four reached steps with their Cairo times (UTC+2).
    expect(
      inStep(OrderStatus.pending, find.text('22 ديسمبر، 12:05')),
      findsOneWidget,
    );
    expect(
      inStep(OrderStatus.confirmed, find.text('22 ديسمبر، 13:05')),
      findsOneWidget,
    );
    expect(
      inStep(OrderStatus.preparing, find.text('22 ديسمبر، 14:05')),
      findsOneWidget,
    );
    expect(
      inStep(OrderStatus.outForDelivery, find.text('22 ديسمبر، 15:05')),
      findsOneWidget,
    );
    expect(
      inStep(OrderStatus.delivered, find.text('تم التوصيل')),
      findsOneWidget,
    );
    expect(
      inStep(OrderStatus.delivered, find.text('لسه ما حصلش')),
      findsOneWidget,
    );
    expect(
      inStep(OrderStatus.delivered, find.byIcon(Icons.radio_button_unchecked)),
      findsOneWidget,
    );
    // Items: sale price with the list price struck through; subtotals.
    final first = find.byKey(const Key('order-line-0'));
    expect(
      find.descendant(of: first, matching: find.text('2 × 32.00 ج.م')),
      findsOneWidget,
    );
    final before = tester.widget<Text>(
      find.descendant(
        of: first,
        matching: find.byKey(const Key('order-line-price-before')),
      ),
    );
    expect(before.data, '35.00 ج.م');
    expect(before.style?.decoration, TextDecoration.lineThrough);
    expect(
      find.descendant(of: first, matching: find.text('64.00 ج.م')),
      findsOneWidget,
    );
    final second = find.byKey(const Key('order-line-1'));
    expect(
      find.descendant(of: second, matching: find.text('1 × 45.00 ج.م')),
      findsOneWidget,
    );
    expect(
      find.descendant(
        of: second,
        matching: find.byKey(const Key('order-line-price-before')),
      ),
      findsNothing,
    );
    // Totals.
    Finder amountOf(String key) => find.descendant(
      of: find.byKey(Key(key)),
      matching: find.byKey(const Key('amount')),
    );
    expect(tester.widget<Text>(amountOf('order-subtotal')).data, '109.00 ج.م');
    expect(
      tester.widget<Text>(amountOf('order-discount-0')).data,
      '\u2066-10.90\u2069 ج.م',
    );
    expect(find.text('كود الخصم ZEBDA10'), findsOneWidget);
    expect(tester.widget<Text>(amountOf('order-delivery')).data, '25.00 ج.م');
    expect(find.text('المطلوب عند الاستلام'), findsOneWidget);
    expect(tester.widget<Text>(amountOf('order-total')).data, '123.10 ج.م');
    // Address and notes.
    expect(
      find.text('شارع عباس العقاد، عمارة 12، الدور 3، شقة 7'),
      findsOneWidget,
    );
    expect(find.text('مدينة نصر، القاهرة'), findsOneWidget);
    expect(find.text('جنب الصيدلية'), findsOneWidget);
    expect(find.text('اتصل قبل ما توصل'), findsOneWidget);
    expect(find.byKey(const Key('order-cancel')), findsNothing);
    expect(
      Directionality.of(tester.element(find.byKey(const Key('order-details')))),
      TextDirection.rtl,
    );
  });

  testWidgets('Cancelled from Confirmed: reached steps, then «تم إلغاء '
      'الطلب» with the customer reason', (tester) async {
    await tall(tester);
    stubOrder(
      () => testOrderDetails(
        status: OrderStatus.cancelled,
        timeline: testTimeline(const [
          OrderStatus.pending,
          OrderStatus.confirmed,
          OrderStatus.cancelled,
        ]),
        cancellationReason: 'غيرت رأيي',
      ),
    );

    await pumpOrdersAt(tester, path, orders: orders);

    expect(find.byKey(const Key('timeline-pending')), findsOneWidget);
    expect(find.byKey(const Key('timeline-confirmed')), findsOneWidget);
    expect(find.byKey(const Key('timeline-preparing')), findsNothing);
    expect(find.byKey(const Key('timeline-delivered')), findsNothing);
    expect(
      inStep(OrderStatus.cancelled, find.text('تم إلغاء الطلب')),
      findsOneWidget,
    );
    expect(
      inStep(OrderStatus.cancelled, find.text('22 ديسمبر، 14:05')),
      findsOneWidget,
    );
    expect(
      inStep(OrderStatus.cancelled, find.text('غيرت رأيي')),
      findsOneWidget,
    );
    expect(
      inStep(OrderStatus.cancelled, find.byIcon(Icons.cancel)),
      findsOneWidget,
    );
  });

  testWidgets('Returned: the delivered path, then «تم إرجاع الطلب»', (
    tester,
  ) async {
    await tall(tester);
    stubOrder(
      () => testOrderDetails(
        status: OrderStatus.returned,
        timeline: testTimeline(const [
          OrderStatus.pending,
          OrderStatus.confirmed,
          OrderStatus.preparing,
          OrderStatus.outForDelivery,
          OrderStatus.delivered,
          OrderStatus.returned,
        ]),
      ),
    );

    await pumpOrdersAt(tester, path, orders: orders);

    for (final s in _happyPath) {
      expect(find.byKey(Key('timeline-${s.name}')), findsOneWidget);
    }
    expect(
      inStep(OrderStatus.returned, find.text('تم إرجاع الطلب')),
      findsOneWidget,
    );
    expect(find.byKey(const Key('timeline-reason')), findsNothing);
  });

  testWidgets('address with missing parts, free delivery, no notes, no '
      'discounts', (tester) async {
    await tall(tester);
    stubOrder(
      () => testOrderDetails(
        address: const OrderAddress(
          label: 'الشغل',
          governorate: 'الجيزة',
          cityArea: 'الدقي',
        ),
        deliveryFee: 0,
        notes: null,
        discounts: const [],
      ),
    );

    await pumpOrdersAt(tester, path, orders: orders);

    expect(find.text('الشغل'), findsOneWidget);
    expect(find.byKey(const Key('order-address-street')), findsNothing);
    expect(find.byKey(const Key('order-address-landmark')), findsNothing);
    expect(find.text('الدقي، الجيزة'), findsOneWidget);
    expect(find.text('مجاني'), findsOneWidget);
    expect(find.byKey(const Key('order-notes')), findsNothing);
    expect(find.byKey(const Key('order-discount-0')), findsNothing);
  });

  group('cancel (AC 7)', () {
    var cancelled = false;

    setUp(() {
      cancelled = false;
      when(() => orders.get('o-1')).thenAnswer(
        (_) async => cancelled
            ? testOrderDetails(
                status: OrderStatus.cancelled,
                timeline: testTimeline(const [
                  OrderStatus.pending,
                  OrderStatus.cancelled,
                ]),
              )
            : testOrderDetails(
                status: OrderStatus.pending,
                canCancel: true,
                timeline: testTimeline(const [OrderStatus.pending]),
              ),
      );
    });

    Future<void> openSheet(WidgetTester tester) async {
      await tall(tester);
      await pumpOrdersAt(tester, path, orders: orders);
      await tester.tap(find.byKey(const Key('order-cancel')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('cancel-sheet')), findsOneWidget);
    }

    FilledButton confirm(WidgetTester tester) =>
        tester.widget<FilledButton>(find.byKey(const Key('cancel-confirm')));

    testWidgets('visible only when canCancel; a preset reason is sent as its '
        'Arabic text, then the order reloads', (tester) async {
      when(() => orders.cancel('o-1', any())).thenAnswer((_) async {
        cancelled = true;
      });

      await openSheet(tester);
      expect(confirm(tester).onPressed, isNull, reason: 'no reason yet');
      await tester.tap(find.byKey(const Key('cancel-reason-byMistake')));
      await tester.pumpAndSettle();
      expect(confirm(tester).onPressed, isNotNull);
      await tester.tap(find.byKey(const Key('cancel-confirm')));
      await tester.pumpAndSettle();

      verify(() => orders.cancel('o-1', 'طلبت بالغلط')).called(1);
      verify(() => orders.get('o-1')).called(2);
      expect(find.byKey(const Key('cancel-sheet')), findsNothing);
      expect(find.byType(SnackBar), findsOneWidget);
      expect(
        find.descendant(
          of: find.byKey(const Key('order-header')),
          matching: find.byKey(const Key('order-status-cancelled')),
        ),
        findsOneWidget,
      );
      expect(find.byKey(const Key('order-cancel')), findsNothing);
    });

    testWidgets('«سبب آخر» requires text (300 max) and sends the typed text', (
      tester,
    ) async {
      when(() => orders.cancel('o-1', any())).thenAnswer((_) async {
        cancelled = true;
      });

      await openSheet(tester);
      await tester.tap(find.byKey(const Key('cancel-reason-other')));
      await tester.pumpAndSettle();
      final field = tester.widget<TextField>(
        find.byKey(const Key('cancel-reason-text')),
      );
      expect(field.decoration?.counterText, '0/300');
      expect(confirm(tester).onPressed, isNull);
      await tester.enterText(
        find.byKey(const Key('cancel-reason-text')),
        '   ',
      );
      await tester.pump();
      expect(confirm(tester).onPressed, isNull, reason: 'blank is empty');
      await tester.enterText(
        find.byKey(const Key('cancel-reason-text')),
        ' العنوان غلط ',
      );
      await tester.pump();
      await tester.tap(find.byKey(const Key('cancel-confirm')));
      await tester.pumpAndSettle();

      verify(() => orders.cancel('o-1', 'العنوان غلط')).called(1);
    });

    testWidgets('«سبب آخر» limit and counter in UTF-16 code units, as the '
        'API counts (emoji = 2) (P4 C6)', (tester) async {
      when(() => orders.cancel('o-1', any())).thenAnswer((_) async {
        cancelled = true;
      });
      await openSheet(tester);
      await tester.tap(find.byKey(const Key('cancel-reason-other')));
      await tester.pumpAndSettle();
      final field = find.byKey(const Key('cancel-reason-text'));
      String counter() =>
          tester.widget<TextField>(field).decoration!.counterText!;
      String text() => tester.widget<TextField>(field).controller!.text;

      await tester.enterText(field, 'ب😀');
      await tester.pump();
      expect(counter(), '3/300');

      // 299 + 2 = 301 > 300: the emoji is not split, it is dropped.
      await tester.enterText(field, '${'ب' * 299}😀');
      await tester.pump();
      expect(text(), 'ب' * 299);
      expect(counter(), '299/300');

      final exact = '${'ب' * 298}😀';
      await tester.enterText(field, exact);
      await tester.pump();
      expect(text(), exact);
      expect(exact.length, 300);
      expect(counter(), '300/300');
      await tester.tap(find.byKey(const Key('cancel-confirm')));
      await tester.pumpAndSettle();

      verify(() => orders.cancel('o-1', exact)).called(1);
    });

    testWidgets('after a cancel the reload keeps the order on screen (no '
        'loading flash) (P4 C6, C2 review suggestion 1)', (tester) async {
      when(() => orders.cancel('o-1', any())).thenAnswer((_) async {});
      await openSheet(tester);
      final reload = Completer<OrderDetails>();
      when(() => orders.get('o-1')).thenAnswer((_) => reload.future);

      await tester.tap(find.byKey(const Key('cancel-reason-byMistake')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('cancel-confirm')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 500));

      expect(reload.isCompleted, isFalse);
      expect(find.byKey(const Key('order-loading')), findsNothing);
      expect(find.byKey(const Key('order-header')), findsOneWidget);

      reload.complete(
        testOrderDetails(
          status: OrderStatus.cancelled,
          timeline: testTimeline(const [
            OrderStatus.pending,
            OrderStatus.cancelled,
          ]),
        ),
      );
      await tester.pumpAndSettle();
      expect(
        find.descendant(
          of: find.byKey(const Key('order-header')),
          matching: find.byKey(const Key('order-status-cancelled')),
        ),
        findsOneWidget,
      );
    });

    testWidgets('closing the sheet sends nothing', (tester) async {
      await openSheet(tester);
      await tester.tapAt(const Offset(10, 10));
      await tester.pumpAndSettle();

      verifyNever(() => orders.cancel(any(), any()));
    });

    testWidgets('409 order.cannot_cancel -> API title in a snackbar and a '
        'reload', (tester) async {
      when(() => orders.cancel('o-1', any())).thenAnswer((_) async {
        cancelled = true; // The admin moved it on meanwhile.
        throw const ApiProblem(
          status: 409,
          code: 'order.cannot_cancel',
          title: 'مش ممكن نلغي الطلب دلوقتي',
        );
      });

      await openSheet(tester);
      await tester.tap(find.byKey(const Key('cancel-reason-changedMind')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('cancel-confirm')));
      await tester.pumpAndSettle();

      expect(find.text('مش ممكن نلغي الطلب دلوقتي'), findsOneWidget);
      verify(() => orders.get('o-1')).called(2);
      expect(find.byKey(const Key('order-cancel')), findsNothing);
    });

    testWidgets('another failure -> snackbar only, no reload', (tester) async {
      when(() => orders.cancel('o-1', any())).thenThrow(const NetworkFailure());

      await openSheet(tester);
      await tester.tap(find.byKey(const Key('cancel-reason-changeOrder')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('cancel-confirm')));
      await tester.pumpAndSettle();

      expect(find.byType(SnackBar), findsOneWidget);
      verify(() => orders.get('o-1')).called(1);
      expect(find.byKey(const Key('order-cancel')), findsOneWidget);
    });

    testWidgets('sheet radios are labelled; targets are 48 dp', (tester) async {
      await openSheet(tester);

      for (final text in [
        'غيرت رأيي',
        'طلبت بالغلط',
        'هغير العنوان أو المنتجات',
        'سبب آخر',
      ]) {
        expect(find.bySemanticsLabel(text), findsOneWidget);
      }
      await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
      await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
    });
  });

  testWidgets('404 -> not-found state with a way to the orders list', (
    tester,
  ) async {
    when(() => orders.get('o-1')).thenThrow(
      const ApiProblem(status: 404, code: 'common.not_found', title: 't'),
    );
    when(() => orders.list(page: 1, pageSize: 20))
        .thenAnswer((_) async => testOrdersPage(const []));

    final container = await pumpOrdersAt(tester, path, orders: orders);

    expect(find.text('الطلب ده مش موجود'), findsOneWidget);
    await tester.tap(find.byKey(const Key('order-not-found-orders')));
    await tester.pumpAndSettle();
    expect(currentLocation(container), AppRoutes.orders);
  });

  testWidgets('error (unknown status on the wire) -> retry, no crash', (
    tester,
  ) async {
    var calls = 0;
    when(() => orders.get('o-1')).thenAnswer((_) async {
      calls++;
      if (calls == 1) {
        throw const UnexpectedFailure();
      }
      return testOrderDetails();
    });

    await pumpOrdersAt(tester, path, orders: orders);

    expect(find.byKey(const Key('error-retry')), findsOneWidget);
    expect(tester.takeException(), isNull);
    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('order-details')), findsOneWidget);
  });

  testWidgets('pull-to-refresh reloads the order', (tester) async {
    var calls = 0;
    when(() => orders.get('o-1')).thenAnswer((_) async {
      calls++;
      return testOrderDetails(
        status: calls == 1 ? OrderStatus.preparing : OrderStatus.outForDelivery,
      );
    });

    await pumpOrdersAt(tester, path, orders: orders);
    await tester.fling(
      find.byKey(const Key('order-details')),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    expect(calls, 2);
    expect(find.byKey(const Key('order-status-outForDelivery')), findsWidgets);
  });

  testWidgets('no overflow at 320 dp and text scale 2.0, incl. the cancel '
      'sheet (AC 13)', (tester) async {
    useSmallScreenLargeText(tester);
    stubOrder(
      () => testOrderDetails(
        status: OrderStatus.confirmed,
        canCancel: true,
        cancellationReason: null,
      ),
    );

    await pumpOrdersAt(tester, path, orders: orders);
    for (var i = 0; i < 10; i++) {
      await tester.drag(
        find.byKey(const Key('order-details')),
        const Offset(0, -400),
      );
      await tester.pumpAndSettle();
    }
    expect(tester.takeException(), isNull);

    await tester.tap(find.byKey(const Key('order-cancel')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('cancel-reason-other')));
    await tester.pumpAndSettle();
    expect(tester.takeException(), isNull);
  });
}

const _happyPath = [
  OrderStatus.pending,
  OrderStatus.confirmed,
  OrderStatus.preparing,
  OrderStatus.outForDelivery,
  OrderStatus.delivered,
];
