import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/app/theme/zebda_colors.dart';
import 'package:zebda_app/core/push/push_permission.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/checkout/presentation/order_placed_screen.dart';
import 'package:zebda_app/features/orders/presentation/order_details_screen.dart';
import 'package:zebda_app/features/orders/presentation/orders_screen.dart';

import '../../support/checkout_fakes.dart';
import '../../support/fake_push_messaging.dart';
import '../../support/orders_fakes.dart';
import '../../support/pump_app.dart';

/// P4 C3 / AC 6: M16 content, navigation, back -> Home, the one-time
/// notification permission request; AC 13 layout.
void main() {
  late MockOrdersRepository orders;
  late FakePushMessaging push;

  setUp(() {
    SharedPreferences.setMockInitialValues({});
    orders = MockOrdersRepository();
    when(
      () => orders.list(
        page: any(named: 'page'),
        pageSize: any(named: 'pageSize'),
      ),
    ).thenAnswer((_) async => testOrdersPage([testOrderSummary()]));
    when(() => orders.get('o-1')).thenAnswer((_) async => testOrderDetails());
    push = FakePushMessaging();
  });

  /// Signed in on Home, then `go` to M16 with the `201` answer as extra.
  Future<ProviderContainer> openPlaced(
    WidgetTester tester, {
    bool withExtra = true,
  }) async {
    final container = await pumpCheckoutAt(
      tester,
      AppRoutes.home,
      checkout: MockCheckoutRepository(),
      orders: orders,
      push: push,
    );
    container
        .read(routerProvider)
        .go(
          AppRoutes.orderPlacedPath('o-1'),
          extra: withExtra ? testPlacedOrder : null,
        );
    await tester.pumpAndSettle();
    return container;
  }

  testWidgets('success icon, headline, number as LTR island, amount to pay '
      'and next step; RTL', (tester) async {
    await openPlaced(tester);

    expect(find.byType(OrderPlacedScreen), findsOneWidget);
    final icon = tester.widget<Icon>(find.byIcon(Icons.check_circle));
    final context = tester.element(find.byType(OrderPlacedScreen));
    expect(icon.color, ZebdaColors.of(context).success);
    expect(find.text('تم استلام طلبك'), findsOneWidget);
    final number = tester.widget<Text>(find.byKey(const Key('placed-number')));
    expect(number.data, 'طلب رقم \u2066ZB-260042\u2069');
    expect(find.text('هتدفع 76.84 ج.م عند الاستلام'), findsOneWidget);
    expect(find.text('هنراجع طلبك ونأكده في أقرب وقت'), findsOneWidget);
    expect(find.text('متابعة الطلب'), findsOneWidget);
    expect(find.text('العودة للرئيسية'), findsOneWidget);
    expect(Directionality.of(context), TextDirection.rtl);
  });

  testWidgets('«متابعة الطلب» -> M18 with M17 under it', (tester) async {
    final container = await openPlaced(tester);

    await tester.tap(find.byKey(const Key('placed-track')));
    await tester.pumpAndSettle();

    expect(currentLocation(container), '/orders/o-1');
    expect(find.byType(OrderDetailsScreen), findsOneWidget);
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    expect(find.byType(OrdersScreen), findsOneWidget);
  });

  testWidgets('«العودة للرئيسية» -> Home', (tester) async {
    final container = await openPlaced(tester);

    await tester.tap(find.byKey(const Key('placed-home')));
    await tester.pumpAndSettle();

    expect(currentLocation(container), '/home');
    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('system back -> Home', (tester) async {
    final container = await openPlaced(tester);

    await tester.binding.handlePopRoute();
    await tester.pumpAndSettle();

    expect(currentLocation(container), '/home');
  });

  testWidgets('without the 201 answer (restored route) it becomes M18, '
      'with no permission request', (tester) async {
    final container = await openPlaced(tester, withExtra: false);

    expect(currentLocation(container), '/orders/o-1');
    expect(find.byType(OrderDetailsScreen), findsOneWidget);
    expect(find.byType(OrderPlacedScreen), findsNothing);
    expect(push.requestPermissionCalls, 0);
  });

  group('notification permission (D-053)', () {
    testWidgets('asked on the first M16 only', (tester) async {
      final container = await openPlaced(tester);
      expect(push.requestPermissionCalls, 1);
      final prefs = await SharedPreferences.getInstance();
      expect(prefs.getBool(PushPermissionPrompt.askedKey), isTrue);

      container.read(routerProvider).go(AppRoutes.home);
      await tester.pumpAndSettle();
      container
          .read(routerProvider)
          .go(AppRoutes.orderPlacedPath('o-2'), extra: testPlacedOrder);
      await tester.pumpAndSettle();

      expect(find.byType(OrderPlacedScreen), findsOneWidget);
      expect(push.requestPermissionCalls, 1);
    });

    testWidgets('push unavailable (no Firebase): no request and the device '
        'is not marked; a later M16 with push asks once (P4 C5)', (
      tester,
    ) async {
      push.isAvailable = false;
      final container = await openPlaced(tester);
      expect(push.requestPermissionCalls, 0);
      final prefs = await SharedPreferences.getInstance();
      expect(prefs.getBool(PushPermissionPrompt.askedKey), isNull);

      // A later build where Firebase starts.
      push.isAvailable = true;
      for (final id in ['o-2', 'o-3']) {
        container.read(routerProvider).go(AppRoutes.home);
        await tester.pumpAndSettle();
        container
            .read(routerProvider)
            .go(AppRoutes.orderPlacedPath(id), extra: testPlacedOrder);
        await tester.pumpAndSettle();
      }

      expect(push.requestPermissionCalls, 1);
      expect(prefs.getBool(PushPermissionPrompt.askedKey), isTrue);
    });

    testWidgets('never when the device was asked before', (tester) async {
      SharedPreferences.setMockInitialValues({
        PushPermissionPrompt.askedKey: true,
      });

      await openPlaced(tester);

      expect(push.requestPermissionCalls, 0);
    });

    testWidgets('never at app start', (tester) async {
      await pumpCheckoutAt(
        tester,
        AppRoutes.home,
        checkout: MockCheckoutRepository(),
        push: push,
      );

      expect(push.requestPermissionCalls, 0);
    });
  });

  testWidgets('no overflow at 320 dp and text scale 2.0; 48 dp labelled '
      'targets', (tester) async {
    useSmallScreenLargeText(tester);
    await openPlaced(tester);

    expect(tester.takeException(), isNull);
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
  });
}
