import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/app/theme/zebda_colors.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/cart/domain/cart.dart';
import 'package:zebda_app/features/cart/presentation/cart_screen.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';

import '../../support/cart_fakes.dart';
import '../../support/catalog_fakes.dart';
import '../../support/pump_app.dart';

/// P2 AC 9 and 11, P3 AC 7 and 10 (M08).
void main() {
  late MockCatalogRepository catalog;

  /// A phone-sized view: the square carousel leaves room for the rest.
  void phoneView(WidgetTester tester) {
    tester.view
      ..physicalSize = const Size(390, 1200)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
  }

  setUp(() {
    catalog = MockCatalogRepository();
    stubCatalog(catalog);
    requestedImageUrls.clear();
  });

  Future<void> pumpDetails(
    WidgetTester tester, {
    ProductDetails? details,
    CartRepository? cart,
  }) async {
    if (tester.view.physicalSize.width != 320) {
      phoneView(tester);
    }
    when(() => catalog.getProduct('p-1'))
        .thenAnswer((_) async => details ?? testDetails());
    await pumpSignedInAt(
      tester,
      AppRoutes.productPath('p-1'),
      catalog: catalog,
      cart: cart,
    );
  }

  Text textOf(WidgetTester tester, String key) =>
      tester.widget<Text>(find.byKey(Key(key)));

  testWidgets('carousel shows all images (large) with an indicator', (
    tester,
  ) async {
    await pumpDetails(tester);

    expect(find.byKey(const Key('details-carousel')), findsOneWidget);
    expect(find.byKey(const Key('details-indicator')), findsOneWidget);
    expect(find.bySemanticsLabel('صورة 1 من 3'), findsOneWidget);
    expect(
      requestedImageUrls,
      contains(Uri.parse('http://localhost:5080/api/v1/images/img-a/large')),
    );

    await tester.fling(
      find.byKey(const Key('details-carousel')),
      const Offset(400, 0),
      1000,
    );
    await tester.pumpAndSettle();
    expect(find.bySemanticsLabel('صورة 2 من 3'), findsOneWidget);
    expect(
      requestedImageUrls,
      contains(Uri.parse('http://localhost:5080/api/v1/images/img-b/large')),
    );
    await tester.fling(
      find.byKey(const Key('details-carousel')),
      const Offset(400, 0),
      1000,
    );
    await tester.pumpAndSettle();
    expect(find.bySemanticsLabel('صورة 3 من 3'), findsOneWidget);
  });

  testWidgets('name, sale price with struck list price, low stock, '
      'description; add-to-cart button', (tester) async {
    await pumpDetails(tester);

    expect(textOf(tester, 'details-name').data, 'جبنة بيضاء');
    expect(textOf(tester, 'price-current').data, '39.00 ج.م');
    final before = textOf(tester, 'price-before');
    expect(before.data, '45.00 ج.م');
    expect(before.style?.decoration, TextDecoration.lineThrough);
    expect(find.text('كمية محدودة'), findsOneWidget);
    expect(find.byIcon(Icons.error_outline), findsOneWidget);
    final context = tester.element(find.byKey(const Key('details-name')));
    expect(
      tester.widget<Icon>(find.byIcon(Icons.error_outline)).color,
      ZebdaColors.of(context).warning,
    );
    expect(find.text('الوصف'), findsOneWidget);
    expect(find.byKey(const Key('details-description')), findsOneWidget);
    expect(find.byKey(const Key('details-add-to-cart')), findsOneWidget);
    expect(find.text('أضف للسلة'), findsOneWidget);
    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
  });

  testWidgets('variant chips switch the price and the stock status', (
    tester,
  ) async {
    await pumpDetails(tester);
    final first = tester.widget<ChoiceChip>(
      find.byKey(const Key('variant-v-1')),
    );
    expect(first.selected, isTrue);

    await tester.tap(find.byKey(const Key('variant-v-2')));
    await tester.pumpAndSettle();

    expect(textOf(tester, 'price-current').data, '85.00 ج.م');
    expect(find.byKey(const Key('price-before')), findsNothing);
    // The stock status and the disabled add-to-cart button.
    expect(find.text('غير متوفر'), findsNWidgets(2));
    expect(find.byIcon(Icons.remove_circle_outline), findsOneWidget);
    final context = tester.element(find.byKey(const Key('details-name')));
    expect(
      tester.widget<Icon>(find.byIcon(Icons.remove_circle_outline)).color,
      Theme.of(context).colorScheme.error,
    );
    expect(
      tester.widget<ChoiceChip>(find.byKey(const Key('variant-v-2'))).selected,
      isTrue,
    );
  });

  testWidgets('single available variant: no chips, «متوفر», badges shown; '
      'no images -> placeholder', (tester) async {
    await pumpDetails(
      tester,
      details: testDetails(
        images: const [],
        description: null,
        promotionBadges: const ['اشتري ٢ واحصل على ١'],
        variants: const [
          ProductVariant(
            id: 'v-1',
            name: '١ كجم',
            price: 12550,
            availability: StockStatus.available,
          ),
        ],
      ),
    );

    expect(find.byKey(const Key('details-variants')), findsNothing);
    expect(textOf(tester, 'details-single-variant').data, '١ كجم');
    expect(textOf(tester, 'price-current').data, '125.50 ج.م');
    expect(find.text('متوفر'), findsOneWidget);
    expect(find.byIcon(Icons.check_circle_outline), findsOneWidget);
    expect(find.byKey(const Key('details-no-image')), findsOneWidget);
    expect(find.bySemanticsLabel('لا توجد صورة'), findsOneWidget);
    expect(find.text('اشتري ٢ واحصل على ١'), findsOneWidget);
    expect(find.text('الوصف'), findsNothing);
  });

  testWidgets('404 shows the unavailable state; back goes home', (
    tester,
  ) async {
    when(() => catalog.getProduct('gone')).thenThrow(
      const ApiProblem(
        status: 404,
        code: 'common.not_found',
        title: 'غير موجود',
      ),
    );
    final container = await pumpSignedInAt(
      tester,
      AppRoutes.productPath('gone'),
      catalog: catalog,
    );

    expect(find.text('المنتج غير متاح'), findsOneWidget);
    await tester.tap(find.byKey(const Key('details-unavailable-back')));
    await tester.pumpAndSettle();
    expect(find.byType(HomeScreen), findsOneWidget);
    expect(currentLocation(container), '/home');
  });

  testWidgets('loading skeleton; other errors show retry', (tester) async {
    final pending = Completer<ProductDetails>();
    var calls = 0;
    when(() => catalog.getProduct('p-1')).thenAnswer((_) {
      calls++;
      return calls == 1 ? pending.future : Future.value(testDetails());
    });
    phoneView(tester);
    await pumpSignedInAt(
      tester,
      AppRoutes.productPath('p-1'),
      catalog: catalog,
    );
    expect(find.byKey(const Key('details-loading')), findsOneWidget);

    pending.completeError(const NetworkFailure());
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('error-retry')), findsOneWidget);

    await tester.tap(find.byKey(const Key('error-retry')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('details-name')), findsOneWidget);
  });

  testWidgets('system back on a deep-linked product goes home', (tester) async {
    await pumpDetails(tester);

    final handled = await tester.binding.handlePopRoute();
    await tester.pumpAndSettle();

    expect(handled, isTrue);
    expect(find.byType(HomeScreen), findsOneWidget);
  });

  testWidgets('no overflow at 320 dp and text scale 2.0', (tester) async {
    tester.view
      ..physicalSize = const Size(320, 640)
      ..devicePixelRatio = 1.0;
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.view.reset);
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await pumpDetails(tester);
    await tester.drag(
      find.byKey(const Key('details-list')),
      const Offset(0, -800),
    );
    await tester.pumpAndSettle();

    expect(tester.takeException(), isNull);
  });

  group('cart (P3 AC 7)', () {
    late MockCartRepository cart;
    late CartQuote quote;

    setUp(() {
      cart = MockCartRepository();
      quote = testQuote(lines: const [], promoCode: null);
      when(() => cart.getCart()).thenAnswer((_) async => quote);
      when(() => cart.quote(promoCode: any(named: 'promoCode')))
          .thenAnswer((_) async => quote);
      when(() => cart.setQuantity(any(), any())).thenAnswer((call) async {
        final quantity = call.positionalArguments[1] as int;
        quote = testQuote(
          lines: [testLine(quantity: quantity, maxPerOrder: 5)],
        );
      });
      when(() => cart.remove(any())).thenAnswer((_) async {
        quote = testQuote(lines: const [], promoCode: null);
      });
    });

    IconButton button(WidgetTester tester, String key) =>
        tester.widget<IconButton>(find.byKey(Key(key)));

    testWidgets('add calls SetCartItem(variant, 1), shows the snackbar; '
        '«عرض السلة» opens the cart tab', (tester) async {
      await pumpDetails(tester, cart: cart);

      await tester.tap(find.byKey(const Key('details-add-to-cart')));
      await tester.pumpAndSettle();

      verify(() => cart.setQuantity('v-1', 1)).called(1);
      verify(() => cart.getCart()).called(2); // session start + re-quote
      expect(find.text('تمت الإضافة للسلة'), findsOneWidget);
      expect(find.byKey(const Key('details-stepper')), findsOneWidget);
      expect(textOf(tester, 'stepper-quantity').data, '1');

      await tester.tap(find.text('عرض السلة'));
      await tester.pumpAndSettle();
      expect(find.byType(CartScreen), findsOneWidget);
    });

    testWidgets('a variant in the cart shows the stepper with its quantity; '
        'switching chips switches between stepper and button', (tester) async {
      quote = testQuote(lines: [testLine(quantity: 3, maxPerOrder: 5)]);
      await pumpDetails(tester, cart: cart);

      expect(find.byKey(const Key('details-add-to-cart')), findsNothing);
      expect(textOf(tester, 'stepper-quantity').data, '3');

      await tester.tap(find.byKey(const Key('variant-v-2')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('details-stepper')), findsNothing);
      final add = tester.widget<FilledButton>(
        find.byKey(const Key('details-add-to-cart')),
      );
      expect(add.onPressed, isNull, reason: 'v-2 is OutOfStock');

      await tester.tap(find.byKey(const Key('variant-v-1')));
      await tester.pumpAndSettle();
      expect(textOf(tester, 'stepper-quantity').data, '3');
    });

    testWidgets('stepper: + sets quantity + 1, disabled at maxPerOrder; '
        '− at 1 is a delete button that removes the line', (tester) async {
      quote = testQuote(lines: [testLine(quantity: 4, maxPerOrder: 5)]);
      await pumpDetails(tester, cart: cart);

      await tester.tap(find.byKey(const Key('stepper-increase')));
      await tester.pumpAndSettle();
      verify(() => cart.setQuantity('v-1', 5)).called(1);
      expect(textOf(tester, 'stepper-quantity').data, '5');
      expect(button(tester, 'stepper-increase').onPressed, isNull);

      for (var quantity = 4; quantity >= 1; quantity--) {
        await tester.tap(find.byKey(const Key('stepper-decrease')));
        await tester.pumpAndSettle();
        verify(() => cart.setQuantity('v-1', quantity)).called(1);
      }
      expect(find.byKey(const Key('stepper-decrease')), findsNothing);
      expect(find.byIcon(Icons.delete_outline), findsOneWidget);
      expect(find.byTooltip('حذف'), findsOneWidget);

      await tester.tap(find.byKey(const Key('stepper-remove')));
      await tester.pumpAndSettle();
      verify(() => cart.remove('v-1')).called(1);
      expect(find.byKey(const Key('details-add-to-cart')), findsOneWidget);
    });

    testWidgets('OutOfStock selected variant: disabled «غير متوفر»', (
      tester,
    ) async {
      await pumpDetails(
        tester,
        cart: cart,
        details: testDetails(
          variants: const [
            ProductVariant(
              id: 'v-9',
              name: '١ كجم',
              price: 9000,
              availability: StockStatus.outOfStock,
            ),
          ],
        ),
      );

      final add = find.byKey(const Key('details-add-to-cart'));
      expect(tester.widget<FilledButton>(add).onPressed, isNull);
      expect(
        find.descendant(of: add, matching: find.text('غير متوفر')),
        findsOneWidget,
      );
    });

    testWidgets('409 cart.item_out_of_stock shows its Arabic title and '
        're-quotes; no success snackbar', (tester) async {
      when(() => cart.setQuantity(any(), any())).thenThrow(
        const ApiProblem(
          status: 409,
          code: 'cart.item_out_of_stock',
          title: 'الكمية المطلوبة غير متوفرة حالياً',
        ),
      );
      await pumpDetails(tester, cart: cart);

      await tester.tap(find.byKey(const Key('details-add-to-cart')));
      await tester.pumpAndSettle();

      expect(find.text('الكمية المطلوبة غير متوفرة حالياً'), findsOneWidget);
      expect(find.text('تمت الإضافة للسلة'), findsNothing);
      verify(() => cart.getCart()).called(2);
    });

    testWidgets('badges are chips', (tester) async {
      await pumpDetails(
        tester,
        cart: cart,
        details: testDetails(promotionBadges: const ['خصم ١٠٪', 'عرض الأسبوع']),
      );

      final badges = find.byKey(const Key('details-badges'));
      expect(
        find.descendant(of: badges, matching: find.byType(Chip)),
        findsNWidgets(2),
      );
      expect(find.text('عرض الأسبوع'), findsOneWidget);
    });

    testWidgets('stepper: RTL, tap targets and labels', (tester) async {
      quote = testQuote(lines: [testLine(quantity: 2, maxPerOrder: 5)]);
      await pumpDetails(tester, cart: cart);

      expect(
        Directionality.of(
          tester.element(find.byKey(const Key('details-stepper'))),
        ),
        TextDirection.rtl,
      );
      expect(find.byTooltip('زيادة الكمية'), findsOneWidget);
      expect(find.byTooltip('تقليل الكمية'), findsOneWidget);
      expect(find.bySemanticsLabel(RegExp('الكمية 2')), findsOneWidget);
      await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
      await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
    });

    testWidgets('no overflow with the stepper at 320 dp and text scale 2.0', (
      tester,
    ) async {
      tester.view
        ..physicalSize = const Size(320, 640)
        ..devicePixelRatio = 1.0;
      tester.platformDispatcher.textScaleFactorTestValue = 2;
      addTearDown(tester.view.reset);
      addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
      quote = testQuote(lines: [testLine(quantity: 2, maxPerOrder: 5)]);

      await pumpDetails(
        tester,
        cart: cart,
        details: testDetails(promotionBadges: const ['خصم ١٠٪ على الألبان']),
      );
      await tester.drag(
        find.byKey(const Key('details-list')),
        const Offset(0, -800),
      );
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('details-stepper')), findsOneWidget);
      expect(tester.takeException(), isNull);
    });
  });

  group('guest and pending add-to-cart (P3.7 AC 6-10)', () {
    late MockCartRepository cart;
    late CartQuote quote;

    setUp(() {
      cart = MockCartRepository();
      quote = testQuote(lines: const [], promoCode: null);
      when(() => cart.getCart()).thenAnswer((_) async => quote);
      when(() => cart.quote(promoCode: any(named: 'promoCode')))
          .thenAnswer((_) async => quote);
      when(() => cart.setQuantity(any(), any())).thenAnswer((call) async {
        quote = testQuote(
          lines: [
            testLine(
              variantId: call.positionalArguments[0] as String,
              quantity: call.positionalArguments[1] as int,
              maxPerOrder: 5,
            ),
          ],
        );
      });
    });

    bool selected(WidgetTester tester, String variantId) => tester
        .widget<ChoiceChip>(find.byKey(Key('variant-$variantId')))
        .selected;

    Future<ProviderContainer> pumpGuest(
      WidgetTester tester,
      String location, {
      ProductDetails? details,
    }) async {
      phoneView(tester);
      when(() => catalog.getProduct('p-1'))
          .thenAnswer((_) async => details ?? testDetails());
      final container = await pumpZebdaApp(
        tester,
        catalogRepository: catalog,
        cartRepository: cart,
        location: location,
      );
      await tester.pumpAndSettle();
      return container;
    }

    Future<ProviderContainer> pumpCustomer(
      WidgetTester tester,
      String location, {
      ProductDetails? details,
    }) async {
      phoneView(tester);
      when(() => catalog.getProduct('p-1'))
          .thenAnswer((_) async => details ?? testDetailsTwoInStock());
      return pumpSignedInAt(tester, location, catalog: catalog, cart: cart);
    }

    String pending(String variantId) =>
        AppRoutes.productPath('p-1', addToCartVariantId: variantId);

    testWidgets('guest «أضف للسلة» opens the login prompt; no cart call; '
        '«تسجيل الدخول» carries the variant in from (AC 6)', (tester) async {
      final container = await pumpGuest(tester, AppRoutes.productPath('p-1'));

      await tester.tap(find.byKey(const Key('details-add-to-cart')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('login-prompt')), findsOneWidget);
      verifyNever(() => cart.setQuantity(any(), any()));
      verifyNever(() => cart.getCart());

      await tester.tap(find.byKey(const Key('login-prompt-login')));
      await tester.pumpAndSettle();
      expect(
        currentLocation(container),
        '/login?from=${Uri.encodeQueryComponent('/products/p-1?addToCart=v-1')}',
      );
    });

    testWidgets('guest on an OutOfStock variant: disabled, no prompt (AC 6)', (
      tester,
    ) async {
      await pumpGuest(tester, AppRoutes.productPath('p-1'));

      await tester.tap(find.byKey(const Key('variant-v-2')));
      await tester.pumpAndSettle();
      final add = find.byKey(const Key('details-add-to-cart'));
      expect(tester.widget<FilledButton>(add).onPressed, isNull);
      expect(
        find.descendant(of: add, matching: find.text('غير متوفر')),
        findsOneWidget,
      );
      await tester.tap(add, warnIfMissed: false);
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('login-prompt')), findsNothing);
    });

    testWidgets('guest with ?addToCart: preselects only, no call, no prompt '
        '(AC 9)', (tester) async {
      await pumpGuest(tester, pending('v-2'), details: testDetailsTwoInStock());

      expect(selected(tester, 'v-2'), isTrue);
      expect(find.byKey(const Key('login-prompt')), findsNothing);
      verifyNever(() => cart.setQuantity(any(), any()));
      expect(find.text('تمت الإضافة للسلة'), findsNothing);
    });

    testWidgets('customer with ?addToCart=v-2: selects it, adds it once, '
        'snackbar and stepper; a rebuild does not add again (AC 7)', (
      tester,
    ) async {
      await pumpCustomer(tester, pending('v-2'));

      expect(selected(tester, 'v-2'), isTrue);
      verify(() => cart.setQuantity('v-2', 1)).called(1);
      expect(find.text('تمت الإضافة للسلة'), findsOneWidget);
      expect(find.byKey(const Key('details-stepper')), findsOneWidget);
      expect(textOf(tester, 'stepper-quantity').data, '1');

      // Rebuild (text-scale change) and a chip round-trip: never re-adds.
      tester.platformDispatcher.textScaleFactorTestValue = 1.3;
      addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('variant-v-1')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('variant-v-2')));
      await tester.pumpAndSettle();
      verifyNever(() => cart.setQuantity(any(), any()));
    });

    testWidgets('variant already in the cart: no call, no snackbar (AC 9)', (
      tester,
    ) async {
      quote = testQuote(lines: [testLine(variantId: 'v-2', quantity: 3)]);
      await pumpCustomer(tester, pending('v-2'));

      expect(selected(tester, 'v-2'), isTrue);
      verifyNever(() => cart.setQuantity(any(), any()));
      expect(find.text('تمت الإضافة للسلة'), findsNothing);
      expect(textOf(tester, 'stepper-quantity').data, '3');
    });

    testWidgets('OutOfStock variant: preselected, no call (AC 9)', (
      tester,
    ) async {
      await pumpCustomer(tester, pending('v-2'), details: testDetails());

      expect(selected(tester, 'v-2'), isTrue);
      verifyNever(() => cart.setQuantity(any(), any()));
      expect(find.text('تمت الإضافة للسلة'), findsNothing);
      final add = tester.widget<FilledButton>(
        find.byKey(const Key('details-add-to-cart')),
      );
      expect(add.onPressed, isNull);
    });

    testWidgets('unknown variant: first variant, no call (AC 9)', (
      tester,
    ) async {
      await pumpCustomer(tester, pending('v-unknown'));

      expect(selected(tester, 'v-1'), isTrue);
      verifyNever(() => cart.setQuantity(any(), any()));
      expect(find.text('تمت الإضافة للسلة'), findsNothing);
    });

    testWidgets('409 during the pending add: Problem title, re-quote, no '
        'success snackbar (AC 10)', (tester) async {
      when(() => cart.setQuantity(any(), any())).thenThrow(
        const ApiProblem(
          status: 409,
          code: 'cart.item_out_of_stock',
          title: 'الكمية المطلوبة غير متوفرة حالياً',
        ),
      );
      await pumpCustomer(tester, pending('v-2'));

      verify(() => cart.setQuantity('v-2', 1)).called(1);
      expect(find.text('الكمية المطلوبة غير متوفرة حالياً'), findsOneWidget);
      expect(find.text('تمت الإضافة للسلة'), findsNothing);
      verify(() => cart.getCart()).called(2); // session start + re-quote
    });

    testWidgets('the cart failing to load: no call, the button stays', (
      tester,
    ) async {
      when(() => cart.getCart()).thenThrow(const NetworkFailure());
      await pumpCustomer(tester, pending('v-2'));

      verifyNever(() => cart.setQuantity(any(), any()));
      expect(find.byKey(const Key('details-add-to-cart')), findsOneWidget);
    });
  });
}
