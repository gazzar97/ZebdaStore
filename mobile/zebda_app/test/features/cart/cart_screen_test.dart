import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/app/theme/zebda_colors.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/cart/domain/cart.dart';
import 'package:zebda_app/features/cart/presentation/cart_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/checkout/presentation/checkout_screen.dart';

import '../../support/cart_fakes.dart';
import '../../support/catalog_fakes.dart';
import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/pump_app.dart';

/// P3 AC 6 and 10 (M09).
void main() {
  late MockCatalogRepository catalog;
  late MockCartRepository cart;
  late CartQuote quote;

  /// Tall enough to show the whole cart without scrolling.
  void tallView(WidgetTester tester) {
    tester.view
      ..physicalSize = const Size(390, 1800)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
  }

  setUp(() {
    catalog = MockCatalogRepository();
    stubCatalog(catalog);
    cart = MockCartRepository();
    quote = testQuote();
    stubCart(cart, quote);
    when(() => cart.getCart()).thenAnswer((_) async => quote);
    when(() => cart.quote(promoCode: any(named: 'promoCode')))
        .thenAnswer((_) async => quote);
  });

  Future<void> pumpCart(WidgetTester tester, {bool tall = true}) async {
    if (tall) {
      tallView(tester);
    }
    await pumpSignedInAt(tester, AppRoutes.cart, catalog: catalog, cart: cart);
  }

  String amountOf(WidgetTester tester, String rowKey) => tester
      .widget<Text>(
        find.descendant(
          of: find.byKey(Key(rowKey)),
          matching: find.byKey(const Key('amount')),
        ),
      )
      .data!;

  BuildContext contextOf(WidgetTester tester) =>
      tester.element(find.byType(CartScreen));

  testWidgets('lines: names, struck list price on sale, issue message with '
      'icon; app bar «السلة»', (tester) async {
    await pumpCart(tester);

    expect(
      find.descendant(of: find.byType(AppBar), matching: find.text('السلة')),
      findsOneWidget,
    );
    expect(find.byKey(const Key('cart-line-v-1')), findsOneWidget);
    expect(find.byKey(const Key('cart-line-v-2')), findsOneWidget);
    final sale = find.byKey(const Key('cart-line-v-1'));
    expect(
      find.descendant(
        of: sale,
        matching: find.byKey(const Key('price-before')),
      ),
      findsOneWidget,
    );
    final issueLine = find.byKey(const Key('cart-line-v-2'));
    expect(
      find.descendant(
        of: issueLine,
        matching: find.text('الكمية المطلوبة غير متوفرة حالياً، قلّل الكمية'),
      ),
      findsOneWidget,
    );
    expect(
      find.descendant(
        of: issueLine,
        matching: find.byIcon(Icons.error_outline),
      ),
      findsOneWidget,
    );
  });

  testWidgets('− at 1 shows the delete icon and removes the line; + is '
      'disabled at maxPerOrder', (tester) async {
    quote = testQuote(
      lines: [
        testLine(quantity: 1),
        testLine(variantId: 'v-3', quantity: 6, maxPerOrder: 6),
      ],
    );
    await pumpCart(tester);

    final first = find.byKey(const Key('cart-line-v-1'));
    final remove = find.descendant(
      of: first,
      matching: find.byKey(const Key('stepper-remove')),
    );
    expect(
      find.descendant(of: first, matching: find.byIcon(Icons.delete_outline)),
      findsOneWidget,
    );
    final capped = find.descendant(
      of: find.byKey(const Key('cart-line-v-3')),
      matching: find.byKey(const Key('stepper-increase')),
    );
    expect(tester.widget<IconButton>(capped).onPressed, isNull);

    quote = testQuote(lines: [testLine(variantId: 'v-3', quantity: 6)]);
    await tester.tap(remove);
    await tester.pumpAndSettle();

    verify(() => cart.remove('v-1')).called(1);
    expect(find.byKey(const Key('cart-line-v-1')), findsNothing);
  });

  testWidgets('+ calls SetCartItem(quantity + 1) and shows the new quote', (
    tester,
  ) async {
    quote = testQuote(lines: [testLine(quantity: 2)]);
    await pumpCart(tester);

    quote = testQuote(lines: [testLine(quantity: 3)], subtotal: 9600);
    await tester.tap(
      find.descendant(
        of: find.byKey(const Key('cart-line-v-1')),
        matching: find.byKey(const Key('stepper-increase')),
      ),
    );
    await tester.pumpAndSettle();

    verify(() => cart.setQuantity('v-1', 3)).called(1);
    expect(amountOf(tester, 'cart-subtotal'), '96.00 ج.م');
  });

  testWidgets('409 shows the Arabic title in a snackbar and re-quotes', (
    tester,
  ) async {
    when(() => cart.setQuantity(any(), any())).thenThrow(
      const ApiProblem(
        status: 409,
        code: 'cart.item_out_of_stock',
        title: 'الكمية المطلوبة غير متوفرة حالياً',
      ),
    );
    await pumpCart(tester);
    clearInteractions(cart);

    await tester.tap(
      find.descendant(
        of: find.byKey(const Key('cart-line-v-1')),
        matching: find.byKey(const Key('stepper-increase')),
      ),
    );
    await tester.pumpAndSettle();

    expect(find.text('الكمية المطلوبة غير متوفرة حالياً'), findsOneWidget);
    verify(() => cart.getCart()).called(1);
  });

  testWidgets('applied code: the code (LTR) and the API message in the '
      'success colour; «إزالة» re-quotes without it', (tester) async {
    await pumpCart(tester);

    expect(find.byKey(const Key('promo-field')), findsNothing);
    final code = tester.widget<Text>(find.byKey(const Key('promo-code')));
    expect(code.data, 'ZEBDA10');
    expect(code.textDirection, TextDirection.ltr);
    final message = tester.widget<Text>(find.byKey(const Key('promo-message')));
    expect(message.data, 'تم تطبيق كود الخصم');
    expect(message.style?.color, ZebdaColors.of(contextOf(tester)).success);
    expect(
      find.bySemanticsLabel(RegExp('كود الخصم ZEBDA10، تم تطبيق كود الخصم')),
      findsOneWidget,
    );

    quote = testQuote(promoCode: null);
    await tester.tap(find.byKey(const Key('promo-remove')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('promo-field')), findsOneWidget);
    expect(find.text('ZEBDA10'), findsNothing);
  });

  testWidgets('a non-applied status shows the API message in the error '
      'colour', (tester) async {
    quote = testQuote(
      promoCode: const PromoCodeResult(
        code: 'WRONG',
        status: PromoCodeStatus.invalid,
        message: 'كود الخصم غير صحيح',
      ),
    );
    await pumpCart(tester);

    final message = tester.widget<Text>(find.byKey(const Key('promo-message')));
    expect(message.data, 'كود الخصم غير صحيح');
    expect(message.style?.color, Theme.of(contextOf(tester)).colorScheme.error);
  });

  testWidgets('typing a code and «تطبيق» sends it with the quote', (
    tester,
  ) async {
    quote = testQuote(promoCode: null);
    await pumpCart(tester);

    final apply = find.byKey(const Key('promo-apply'));
    expect(tester.widget<FilledButton>(apply).onPressed, isNull);
    expect(find.text('كود الخصم'), findsOneWidget);
    await tester.enterText(find.byKey(const Key('promo-field')), 'zebda10');
    await tester.pump();

    quote = testQuote();
    await tester.tap(apply);
    await tester.pumpAndSettle();

    verify(() => cart.quote(promoCode: 'zebda10')).called(1);
    expect(find.byKey(const Key('promo-code')), findsOneWidget);
  });

  testWidgets('totals: subtotal, discounts as negative amounts with labels, '
      'delivery fee, total in titleMedium', (tester) async {
    await pumpCart(tester);

    expect(amountOf(tester, 'cart-subtotal'), '64.00 ج.م');
    expect(find.text('خصم ١٠٪ على الألبان'), findsOneWidget);
    expect(amountOf(tester, 'cart-discount-0'), '\u2066-6.40\u2069 ج.م');
    expect(find.text('كود الخصم ZEBDA10'), findsOneWidget);
    expect(amountOf(tester, 'cart-discount-1'), '\u2066-5.76\u2069 ج.م');
    expect(amountOf(tester, 'cart-delivery'), '25.00 ج.م');
    expect(amountOf(tester, 'cart-total'), '76.84 ج.م');
    final total = tester.widget<Text>(
      find.descendant(
        of: find.byKey(const Key('cart-total')),
        matching: find.byKey(const Key('amount')),
      ),
    );
    expect(
      total.style?.fontSize,
      Theme.of(contextOf(tester)).textTheme.titleMedium?.fontSize,
    );
    expect(find.text('المجموع'), findsOneWidget);
    expect(find.text('التوصيل'), findsOneWidget);
    expect(find.text('الإجمالي'), findsOneWidget);
  });

  testWidgets('free-delivery text and progress come from the quote; minimum '
      'order notice when not met', (tester) async {
    await pumpCart(tester);

    expect(find.text('أضف 448.16 ج.م للتوصيل المجاني'), findsOneWidget);
    final bar = tester.widget<LinearProgressIndicator>(
      find.byKey(const Key('free-delivery-bar')),
    );
    expect(bar.value, closeTo((50000 - 44816) / 50000, 1e-9));
    expect(find.text('الحد الأدنى للطلب 150.00 ج.م'), findsOneWidget);
    expect(find.byKey(const Key('free-delivery-reached')), findsNothing);
  });

  testWidgets('delivery «مجاني» and «التوصيل مجاني» when free; no minimum '
      'notice when met', (tester) async {
    quote = testQuote(
      deliveryFee: 0,
      freeDeliveryRemaining: 0,
      meetsMinimumOrder: true,
      canCheckout: true,
    );
    await pumpCart(tester);

    expect(amountOf(tester, 'cart-delivery'), 'مجاني');
    expect(find.text('التوصيل مجاني'), findsOneWidget);
    expect(find.byIcon(Icons.local_shipping_outlined), findsOneWidget);
    expect(find.byKey(const Key('free-delivery-bar')), findsNothing);
    expect(find.byKey(const Key('minimum-order')), findsNothing);
  });

  testWidgets('every line has an issue: fee 0 but an amount still missing '
      '-> delivery 0.00, not «مجاني» (review round 1)', (tester) async {
    quote = testQuote(
      lines: [testIssueLine()],
      discounts: const [],
      subtotal: 0,
      discountTotal: 0,
      deliveryFee: 0,
      freeDeliveryRemaining: 50000,
      total: 0,
      promoCode: null,
    );
    await pumpCart(tester);

    expect(amountOf(tester, 'cart-delivery'), '0.00 ج.م');
    expect(find.text('مجاني'), findsNothing);
    expect(find.byKey(const Key('free-delivery-reached')), findsNothing);
    expect(find.text('أضف 500.00 ج.م للتوصيل المجاني'), findsOneWidget);
  });

  testWidgets('no free-delivery block when the fee applies with no '
      'threshold left to show', (tester) async {
    quote = testQuote(freeDeliveryThreshold: 0, freeDeliveryRemaining: 0);
    await pumpCart(tester);

    expect(find.byKey(const Key('free-delivery-progress')), findsNothing);
    expect(find.byKey(const Key('free-delivery-reached')), findsNothing);
  });

  testWidgets('no credit or group controls (P5)', (tester) async {
    quote = testQuote(meetsMinimumOrder: true, canCheckout: true);
    await pumpCart(tester);

    expect(find.byType(Switch), findsNothing);
    expect(find.byType(SwitchListTile), findsNothing);
    expect(find.textContaining('صحابك'), findsNothing);
    expect(find.textContaining('رصيد'), findsNothing);
  });

  group('checkout button (P4 C3, AC 3)', () {
    FilledButton checkoutButton(WidgetTester tester) =>
        tester.widget<FilledButton>(find.byKey(const Key('cart-checkout')));

    testWidgets('«إتمام الطلب» under the totals, full width, disabled while '
        'the quote cannot be checked out', (tester) async {
      quote = testQuote();
      await pumpCart(tester);

      final button = find.byKey(const Key('cart-checkout'));
      expect(
        find.descendant(of: button, matching: find.text('إتمام الطلب')),
        findsOneWidget,
      );
      expect(checkoutButton(tester).onPressed, isNull);
      final totals = tester.getRect(find.byKey(const Key('cart-totals')));
      final rect = tester.getRect(button);
      expect(rect.top, greaterThan(totals.bottom));
      expect(rect.width, totals.width);
      expect(rect.height, greaterThanOrEqualTo(48));
    });

    testWidgets('enabled with canCheckout; opens M14', (tester) async {
      quote = testQuote(meetsMinimumOrder: true, canCheckout: true);
      tallView(tester);
      final profile = MockProfileRepository();
      when(() => profile.listAddresses()).thenAnswer((_) async => const []);
      final container = await pumpSignedInAt(
        tester,
        AppRoutes.cart,
        catalog: catalog,
        cart: cart,
        profileRepository: profile,
      );

      expect(checkoutButton(tester).onPressed, isNotNull);
      await tester.tap(find.byKey(const Key('cart-checkout')));
      await tester.pumpAndSettle();

      expect(currentLocation(container), '/checkout');
      expect(find.byType(CheckoutScreen), findsOneWidget);
    });
  });

  group('promo code edited in place (P4 C3, AC 3)', () {
    const invalid = PromoCodeResult(
      code: 'WRONG',
      status: PromoCodeStatus.invalid,
      message: 'كود الخصم غير صحيح',
    );

    testWidgets('an unapplied code stays in the field; editing it and '
        '«تطبيق» re-quotes with the new code, without «إزالة»', (tester) async {
      quote = testQuote(promoCode: invalid);
      await pumpCart(tester);

      final field = find.byKey(const Key('promo-field'));
      expect(tester.widget<TextField>(field).controller!.text, 'WRONG');
      expect(find.byKey(const Key('promo-result')), findsNothing);
      expect(find.byKey(const Key('promo-remove')), findsOneWidget);
      expect(
        tester
            .widget<FilledButton>(find.byKey(const Key('promo-apply')))
            .onPressed,
        isNotNull,
      );

      await tester.enterText(field, 'ZEBDA10');
      await tester.pump();
      quote = testQuote();
      clearInteractions(cart);
      await tester.tap(find.byKey(const Key('promo-apply')));
      await tester.pumpAndSettle();

      verify(() => cart.quote(promoCode: 'ZEBDA10')).called(1);
      verifyNever(() => cart.getCart());
      expect(find.byKey(const Key('promo-result')), findsOneWidget);
      expect(find.byKey(const Key('promo-field')), findsNothing);
    });

    testWidgets('re-applying a still unapplied code keeps the new code in '
        'the field; «إزالة» clears it', (tester) async {
      quote = testQuote(promoCode: invalid);
      await pumpCart(tester);

      await tester.enterText(find.byKey(const Key('promo-field')), 'other');
      await tester.pump();
      quote = testQuote(
        promoCode: const PromoCodeResult(
          code: 'OTHER',
          status: PromoCodeStatus.notApplicable,
          message: 'كود الخصم لا ينطبق على هذا الطلب',
        ),
      );
      await tester.tap(find.byKey(const Key('promo-apply')));
      await tester.pumpAndSettle();

      verify(() => cart.quote(promoCode: 'other')).called(1);
      TextField field() =>
          tester.widget<TextField>(find.byKey(const Key('promo-field')));
      expect(field().controller!.text, 'OTHER');
      expect(find.text('كود الخصم لا ينطبق على هذا الطلب'), findsOneWidget);

      quote = testQuote(promoCode: null);
      await tester.tap(find.byKey(const Key('promo-remove')));
      await tester.pumpAndSettle();

      expect(field().controller!.text, isEmpty);
      expect(find.byKey(const Key('promo-message')), findsNothing);
    });

    testWidgets('a quote without promoCode for a sent code clears the field '
        'and the code sent later', (tester) async {
      quote = testQuote(promoCode: invalid);
      await pumpCart(tester);

      quote = testQuote(promoCode: null);
      await tester.enterText(find.byKey(const Key('promo-field')), 'ZEBDA10');
      await tester.pump();
      await tester.tap(find.byKey(const Key('promo-apply')));
      await tester.pumpAndSettle();

      expect(
        tester
            .widget<TextField>(find.byKey(const Key('promo-field')))
            .controller!
            .text,
        isEmpty,
      );
      clearInteractions(cart);
      await tester.drag(
        find.byKey(const Key('cart-list')),
        const Offset(0, 300),
      );
      await tester.pumpAndSettle();
      verify(() => cart.getCart()).called(1);
      verifyNever(() => cart.quote(promoCode: any(named: 'promoCode')));
    });
  });

  testWidgets('empty cart: «سلتك فاضية» and «تصفح المنتجات» -> home', (
    tester,
  ) async {
    quote = testQuote(lines: const [], promoCode: null);
    await pumpCart(tester);

    expect(find.text('سلتك فاضية'), findsOneWidget);
    expect(find.byKey(const Key('cart-totals')), findsNothing);
    await tester.tap(find.text('تصفح المنتجات'));
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('loading skeleton, then error with retry', (tester) async {
    final pending = Completer<CartQuote>();
    var calls = 0;
    when(() => cart.getCart()).thenAnswer((_) {
      calls++;
      return calls == 1 ? pending.future : Future.value(quote);
    });
    tallView(tester);
    final profile = MockProfileRepository();
    stubSignedIn(profile);
    final container = await pumpZebdaApp(
      tester,
      profileRepository: profile,
      tokenStore: InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
      catalogRepository: catalog,
      cartRepository: cart,
      location: AppRoutes.cart,
    );
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('cart-loading')), findsOneWidget);
    expect(currentLocation(container), '/cart');

    pending.completeError(const NetworkFailure());
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('error-retry')), findsOneWidget);

    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('cart-line-v-1')), findsOneWidget);
  });

  testWidgets('busy: progress line and disabled controls', (tester) async {
    final pending = Completer<void>();
    when(() => cart.setQuantity(any(), any()))
        .thenAnswer((_) => pending.future);
    await pumpCart(tester);
    expect(find.byKey(const Key('cart-busy')), findsNothing);

    await tester.tap(
      find.descendant(
        of: find.byKey(const Key('cart-line-v-1')),
        matching: find.byKey(const Key('stepper-increase')),
      ),
    );
    await tester.pump();

    expect(find.byKey(const Key('cart-busy')), findsOneWidget);
    expect(
      tester
          .widget<TextButton>(find.byKey(const Key('promo-remove')))
          .onPressed,
      isNull,
    );
    for (final button in tester.widgetList<IconButton>(
      find.descendant(
        of: find.byKey(const Key('cart-list')),
        matching: find.byType(IconButton),
      ),
    )) {
      expect(button.onPressed, isNull);
    }

    pending.complete();
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('cart-busy')), findsNothing);
  });

  testWidgets('pull-to-refresh re-quotes', (tester) async {
    await pumpCart(tester);
    clearInteractions(cart);
    quote = testQuote(lines: [testLine()]);

    await tester.fling(
      find.byKey(const Key('cart-list')),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    verifyNever(() => cart.quote(promoCode: any(named: 'promoCode')));
    verify(() => cart.getCart()).called(1);
    expect(find.byKey(const Key('cart-line-v-2')), findsNothing);
  });

  testWidgets('RTL; 48 dp targets; icon buttons labelled', (tester) async {
    await pumpCart(tester);

    expect(Directionality.of(contextOf(tester)), TextDirection.rtl);
    expect(find.byTooltip('زيادة الكمية'), findsNWidgets(2));
    expect(find.byTooltip('تقليل الكمية'), findsNWidgets(2));
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
  });

  testWidgets('no overflow at 320 dp and text scale 2.0', (tester) async {
    tester.view
      ..physicalSize = const Size(320, 640)
      ..devicePixelRatio = 1.0;
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.view.reset);
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    await pumpCart(tester, tall: false);

    for (var i = 0; i < 6; i++) {
      await tester.drag(
        find.byKey(const Key('cart-list')),
        const Offset(0, -500),
      );
      await tester.pumpAndSettle();
    }
    expect(find.byKey(const Key('cart-total')), findsOneWidget);
    expect(tester.takeException(), isNull);

    quote = testQuote(promoCode: null);
    await tester.fling(
      find.byKey(const Key('cart-list')),
      const Offset(0, 3000),
      3000,
    );
    await tester.pumpAndSettle();
    expect(tester.takeException(), isNull);
  });
}
