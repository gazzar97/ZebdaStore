import 'dart:async';
import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:zebda_app/app/router.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart'
    show ZebdaApiClient;
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/features/cart/domain/cart.dart';
import 'package:zebda_app/features/cart/presentation/cart_screen.dart';
import 'package:zebda_app/features/catalog/presentation/home_screen.dart';
import 'package:zebda_app/features/checkout/data/api_checkout_repository.dart';
import 'package:zebda_app/features/checkout/domain/checkout.dart';
import 'package:zebda_app/features/checkout/presentation/checkout_screen.dart';
import 'package:zebda_app/features/checkout/presentation/order_placed_screen.dart';
import 'package:zebda_app/features/orders/presentation/orders_screen.dart';
import 'package:zebda_app/features/profile/domain/profile.dart';
import 'package:zebda_app/features/profile/presentation/address_form_screen.dart';

import '../../support/cart_fakes.dart';
import '../../support/checkout_fakes.dart';
import '../../support/fakes.dart';
import '../../support/mocks.dart';
import '../../support/orders_fakes.dart';
import '../../support/pump_app.dart';

/// P4 C3: M14 load (AC 4), submit outcomes (AC 5), RTL, 320 dp at text
/// scale 2.0 and touch targets (AC 13).
void main() {
  late MockCheckoutRepository checkout;
  late MockCartRepository cart;
  late CartQuote quote;

  /// Inputs and keys of every `placeOrder`, in order.
  late List<PlaceOrderInput> inputs;
  late List<String> keys;

  setUpAll(registerCheckoutFallbacks);

  setUp(() {
    SharedPreferences.setMockInitialValues({});
    checkout = MockCheckoutRepository();
    inputs = [];
    keys = [];
    quote = checkoutQuote();
    cart = MockCartRepository();
    stubCart(cart, quote);
    when(() => cart.getCart()).thenAnswer((_) async => quote);
    when(() => cart.quote(promoCode: any(named: 'promoCode')))
        .thenAnswer((_) async => quote);
  });

  void stubPlace(Future<PlacedOrder> Function() answer) {
    when(
      () => checkout.placeOrder(
        any(),
        idempotencyKey: any(named: 'idempotencyKey'),
      ),
    ).thenAnswer((call) {
      inputs.add(call.positionalArguments.single as PlaceOrderInput);
      keys.add(call.namedArguments[#idempotencyKey] as String);
      return answer();
    });
  }

  void tallView(WidgetTester tester) {
    tester.view
      ..physicalSize = const Size(390, 1600)
      ..devicePixelRatio = 1.0;
    addTearDown(tester.view.reset);
  }

  /// M09 -> M14 with the checkout button.
  Future<ProviderContainer> openCheckout(
    WidgetTester tester, {
    List<Address>? addresses,
    MockProfileRepository? profile,
  }) async {
    tallView(tester);
    final container = await pumpCheckoutAt(
      tester,
      AppRoutes.cart,
      checkout: checkout,
      cart: cart,
      addresses: addresses,
      profile: profile,
    );
    await openCheckoutFromCart(tester);
    expect(find.byType(CheckoutScreen), findsOneWidget);
    return container;
  }

  Finder inCard(Finder matching) => find.descendant(
    of: find.byKey(const Key('checkout-address')),
    matching: matching,
  );

  FilledButton confirm(WidgetTester tester) =>
      tester.widget<FilledButton>(find.byKey(const Key('checkout-confirm')));

  Future<void> tapConfirm(WidgetTester tester) async {
    await tester.tap(find.byKey(const Key('checkout-confirm')));
    await tester.pumpAndSettle();
  }

  group('load (AC 4)', () {
    testWidgets('default address, COD row, notes counter, summary and the '
        'confirm label with the total; RTL', (tester) async {
      final container = await openCheckout(tester);

      expect(currentLocation(container), '/checkout');
      expect(
        find.descendant(
          of: find.byType(AppBar),
          matching: find.text('إتمام الطلب'),
        ),
        findsOneWidget,
      );
      expect(inCard(find.text('العنوان')), findsOneWidget);
      expect(inCard(find.text('البيت')), findsOneWidget);
      expect(
        inCard(find.text('شارع عباس العقاد، مدينة نصر، القاهرة')),
        findsOneWidget,
      );
      expect(inCard(find.text('تغيير')), findsOneWidget);
      expect(find.text('طريقة الدفع'), findsOneWidget);
      expect(
        find.descendant(
          of: find.byKey(const Key('checkout-payment')),
          matching: find.byIcon(Icons.payments_outlined),
        ),
        findsOneWidget,
      );
      expect(find.text('الدفع عند الاستلام'), findsOneWidget);
      final notes = tester.widget<TextField>(
        find.byKey(const Key('checkout-notes')),
      );
      expect(notes.decoration?.counterText, '0/300');
      expect(find.text('ملاحظات للتوصيل'), findsOneWidget);
      expect(find.text('0/300'), findsOneWidget);
      expect(find.text('ملخص الطلب'), findsOneWidget);
      expect(find.text('منتج واحد'), findsOneWidget);
      expect(find.byKey(const Key('cart-total')), findsOneWidget);
      expect(find.text('تأكيد الطلب · 76.84 ج.م'), findsOneWidget);
      expect(confirm(tester).onPressed, isNotNull);
      expect(
        Directionality.of(tester.element(find.byType(CheckoutScreen))),
        TextDirection.rtl,
      );
      verify(() => cart.quote(promoCode: null)).called(1);
    });

    testWidgets('the line count expands to the lines', (tester) async {
      await openCheckout(tester);
      expect(find.byKey(const Key('checkout-line-v-1')), findsNothing);

      await tester.tap(find.text('منتج واحد'));
      await tester.pumpAndSettle();

      final line = find.byKey(const Key('checkout-line-v-1'));
      expect(
        find.descendant(of: line, matching: find.text('لبن كامل الدسم')),
        findsOneWidget,
      );
      expect(
        find.descendant(of: line, matching: find.text('2 × 32.00 ج.م')),
        findsOneWidget,
      );
      expect(
        find.descendant(of: line, matching: find.text('64.00 ج.م')),
        findsOneWidget,
      );
    });

    testWidgets('no address: «أضف عنوان التوصيل» and confirm disabled', (
      tester,
    ) async {
      await openCheckout(tester, addresses: const []);

      expect(inCard(find.text('أضف عنوان التوصيل')), findsOneWidget);
      expect(find.byKey(const Key('checkout-change-address')), findsNothing);
      expect(confirm(tester).onPressed, isNull);
    });

    testWidgets('canCheckout false on load -> M09 (reloaded) with the '
        'snackbar (D12)', (tester) async {
      tallView(tester);
      await pumpCheckoutAt(
        tester,
        AppRoutes.cart,
        checkout: checkout,
        cart: cart,
      );
      // The cart changed after M09 showed it.
      when(() => cart.quote(promoCode: any(named: 'promoCode')))
          .thenAnswer((_) async => checkoutQuote(canCheckout: false));
      clearInteractions(cart);

      await openCheckoutFromCart(tester);

      expect(find.byType(CheckoutScreen), findsNothing);
      expect(find.byType(CartScreen), findsOneWidget);
      expect(
        find.text('في تغييرات في سلتك، راجعها قبل إتمام الطلب'),
        findsOneWidget,
      );
      verify(() => cart.getCart()).called(1);
    });

    testWidgets('a failing load shows the error with retry', (tester) async {
      tallView(tester);
      await pumpCheckoutAt(
        tester,
        AppRoutes.cart,
        checkout: checkout,
        cart: cart,
      );
      var fail = true;
      when(() => cart.quote(promoCode: any(named: 'promoCode'))).thenAnswer(
        (_) async => fail ? throw const NetworkFailure() : checkoutQuote(),
      );
      await openCheckoutFromCart(tester);

      expect(find.byKey(const Key('error-retry')), findsOneWidget);
      fail = false;
      await tester.tap(find.byKey(const Key('error-retry')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('checkout-confirm')), findsOneWidget);
    });
  });

  group('address', () {
    testWidgets('the sheet lists the addresses as radios and selects another', (
      tester,
    ) async {
      await openCheckout(tester);

      await tester.tap(find.byKey(const Key('checkout-change-address')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('address-option-a-1')), findsOneWidget);
      await tester.tap(find.byKey(const Key('address-option-a-2')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('address-sheet')), findsNothing);
      expect(inCard(find.text('الشغل')), findsOneWidget);

      stubPlace(() async => testPlacedOrder);
      await tapConfirm(tester);
      expect(inputs.single.addressId, 'a-2');
    });

    Future<void> fillAddressForm(WidgetTester tester) async {
      for (final (field, text) in [
        ('label', 'البيت الجديد'),
        ('governorate', 'الجيزة'),
        ('cityArea', 'الدقي'),
        ('street', 'شارع التحرير'),
      ]) {
        await tester.enterText(find.byKey(Key('address-$field')), text);
      }
      await tester.pump();
      final save = find.byKey(const Key('address-save'));
      await tester.ensureVisible(save);
      await tester.tap(save);
      await tester.pumpAndSettle();
    }

    MockProfileRepository profileCreating(List<Address> addresses) {
      final profile = MockProfileRepository();
      when(() => profile.listAddresses()).thenAnswer((_) async => addresses);
      when(
        () => profile.createAddress(any()),
      ).thenAnswer((_) async => testAddress(id: 'a-9', label: 'البيت الجديد'));
      return profile;
    }

    setUpAll(() => registerFallbackValue(testDraft()));

    testWidgets('«إضافة عنوان جديد» in the sheet: the form, then back on M14 '
        'with the new address selected (D13)', (tester) async {
      final container = await openCheckout(
        tester,
        profile: profileCreating(testAddresses()),
      );

      await tester.tap(find.byKey(const Key('checkout-change-address')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('address-add-new')));
      await tester.pumpAndSettle();
      expect(currentLocation(container), '/checkout/addresses/new');
      expect(find.byType(AddressFormScreen), findsOneWidget);

      await fillAddressForm(tester);

      expect(currentLocation(container), '/checkout');
      expect(inCard(find.text('البيت الجديد')), findsOneWidget);
      stubPlace(() async => testPlacedOrder);
      await tapConfirm(tester);
      expect(inputs.single.addressId, 'a-9');
    });

    testWidgets('no address: «أضف عنوان التوصيل» opens the form and enables '
        'confirm with the new address', (tester) async {
      await openCheckout(tester, profile: profileCreating(const []));

      await tester.tap(find.byKey(const Key('checkout-add-address')));
      await tester.pumpAndSettle();
      await fillAddressForm(tester);

      expect(inCard(find.text('البيت الجديد')), findsOneWidget);
      expect(confirm(tester).onPressed, isNotNull);
    });

    testWidgets('closing the form without saving keeps M14 as it was', (
      tester,
    ) async {
      await openCheckout(tester, addresses: const []);

      await tester.tap(find.byKey(const Key('checkout-add-address')));
      await tester.pumpAndSettle();
      await tester.tap(find.byType(BackButton));
      await tester.pumpAndSettle();

      expect(find.byType(CheckoutScreen), findsOneWidget);
      expect(confirm(tester).onPressed, isNull);
    });
  });

  group('confirm (AC 5)', () {
    testWidgets('sends the shown total, the notes and the cart code; 201 -> '
        'cart reloaded, M16 replaces M14, back -> Home', (tester) async {
      quote = checkoutQuote();
      stubPlace(() async => testPlacedOrder);
      final container = await openCheckout(tester);
      await tester.enterText(
        find.byKey(const Key('checkout-notes')),
        'الدور التالت',
      );
      await tester.pump();
      expect(find.text('12/300'), findsOneWidget);
      clearInteractions(cart);

      await tapConfirm(tester);

      expect(
        inputs.single,
        const PlaceOrderInput(
          addressId: 'a-1',
          expectedTotal: 7684,
          notes: 'الدور التالت',
        ),
      );
      verify(() => cart.getCart()).called(1);
      expect(currentLocation(container), '/orders/o-1/placed');
      expect(find.byType(OrderPlacedScreen), findsOneWidget);
      expect(find.byType(CheckoutScreen), findsNothing);
      expect(find.byType(CartScreen), findsNothing);

      await tester.binding.handlePopRoute();
      await tester.pumpAndSettle();
      expect(currentLocation(container), '/home');
      expect(find.byType(HomeScreen), findsOneWidget);
    });

    testWidgets('price_changed: the new quote in the summary and the dialog; '
        '«تأكيد بالإجمالي الجديد» sends the new total with a new key', (
      tester,
    ) async {
      var calls = 0;
      stubPlace(() async {
        if (++calls == 1) {
          throw CheckoutPriceChanged(checkoutQuote(total: 8000));
        }
        return testPlacedOrder;
      });
      final container = await openCheckout(tester);

      await tapConfirm(tester);

      final dialog = find.byKey(const Key('price-changed-dialog'));
      expect(dialog, findsOneWidget);
      expect(
        find.descendant(of: dialog, matching: find.text('تغيّر إجمالي الطلب')),
        findsOneWidget,
      );
      expect(
        find.descendant(of: dialog, matching: find.text('80.00 ج.م')),
        findsOneWidget,
      );
      expect(find.text('تأكيد الطلب · 80.00 ج.م'), findsOneWidget);

      await tester.tap(find.byKey(const Key('price-changed-confirm')));
      await tester.pumpAndSettle();

      expect(inputs.map((i) => i.expectedTotal), [7684, 8000]);
      expect(keys, ['key-1', 'key-2']);
      expect(currentLocation(container), '/orders/o-1/placed');
    });

    testWidgets('price_changed: «رجوع للسلة» -> M09, reloaded', (tester) async {
      stubPlace(
        () async => throw CheckoutPriceChanged(checkoutQuote(total: 8000)),
      );
      final container = await openCheckout(tester);
      await tapConfirm(tester);
      clearInteractions(cart);

      await tester.tap(find.byKey(const Key('price-changed-back')));
      await tester.pumpAndSettle();

      expect(currentLocation(container), '/cart');
      expect(find.byType(CartScreen), findsOneWidget);
      verify(() => cart.getCart()).called(1);
    });

    for (final code in [
      'checkout.cart_has_issues',
      'checkout.insufficient_stock',
      'checkout.below_minimum_order',
      'pricing.promo_invalid',
      'checkout.price_changed',
    ]) {
      testWidgets('$code -> snackbar with the title, M09 reloaded', (
        tester,
      ) async {
        stubPlace(
          () async =>
              throw CheckoutCartProblem(code: code, title: 'راجع السلة'),
        );
        final container = await openCheckout(tester);
        clearInteractions(cart);

        await tapConfirm(tester);

        expect(currentLocation(container), '/cart');
        expect(find.byType(CartScreen), findsOneWidget);
        expect(
          find.descendant(
            of: find.byType(SnackBar),
            matching: find.text('راجع السلة'),
          ),
          findsOneWidget,
        );
        verify(() => cart.getCart()).called(1);
      });
    }

    for (final code in [
      'checkout.cart_empty',
      'common.idempotency_in_progress',
    ]) {
      testWidgets('$code -> snackbar, cart reloaded, M17 (D7)', (tester) async {
        stubPlace(
          () async => throw CheckoutAlreadyPlaced(
            code: code,
            title: 'سلتك فاضية، أضف منتجات الأول',
          ),
        );
        final container = await openCheckout(tester);
        clearInteractions(cart);

        await tapConfirm(tester);

        expect(currentLocation(container), '/orders');
        expect(find.byType(OrdersScreen), findsOneWidget);
        expect(find.text('سلتك فاضية، أضف منتجات الأول'), findsOneWidget);
        verify(() => cart.getCart()).called(1);
      });
    }

    testWidgets('400 errors.addressId -> the message on the address card', (
      tester,
    ) async {
      stubPlace(
        () async => throw const CheckoutAddressInvalid('العنوان غير موجود'),
      );
      await openCheckout(tester);

      await tapConfirm(tester);

      expect(find.byType(CheckoutScreen), findsOneWidget);
      expect(
        inCard(find.byKey(const Key('checkout-address-error'))),
        findsOneWidget,
      );
      expect(find.text('العنوان غير موجود'), findsOneWidget);
    });

    testWidgets('429 -> snackbar with the title, stays on M14', (tester) async {
      stubPlace(
        () async => throw const CheckoutOtherFailure(
          ApiProblem(
            status: 429,
            code: 'common.rate_limited',
            title: 'طلبات كثيرة، حاول بعد قليل',
          ),
        ),
      );
      await openCheckout(tester);

      await tapConfirm(tester);

      expect(find.byType(CheckoutScreen), findsOneWidget);
      expect(find.text('طلبات كثيرة، حاول بعد قليل'), findsOneWidget);
      expect(find.byKey(const Key('checkout-retry-snack')), findsNothing);
      expect(confirm(tester).onPressed, isNotNull);
    });

    testWidgets('network failure -> snackbar with retry; retry sends the '
        'same key', (tester) async {
      var calls = 0;
      stubPlace(() async {
        if (++calls == 1) {
          throw const CheckoutOtherFailure(NetworkFailure());
        }
        return testPlacedOrder;
      });
      final container = await openCheckout(tester);

      await tapConfirm(tester);
      final snack = find.byKey(const Key('checkout-retry-snack'));
      expect(snack, findsOneWidget);
      expect(
        find.descendant(
          of: snack,
          matching: find.text('تحقق من اتصالك بالإنترنت ثم حاول مرة أخرى'),
        ),
        findsOneWidget,
      );
      await tester.tap(
        find.descendant(of: snack, matching: find.text('إعادة المحاولة')),
      );
      await tester.pumpAndSettle();

      expect(keys, ['key-1', 'key-1']);
      expect(currentLocation(container), '/orders/o-1/placed');
    });

    testWidgets('201: M16 opens while GET /cart is still pending (P4 C6, C3 '
        'review suggestion 2)', (tester) async {
      stubPlace(() async => testPlacedOrder);
      final container = await openCheckout(tester);
      clearInteractions(cart);
      final cartReload = Completer<CartQuote>();
      when(() => cart.getCart()).thenAnswer((_) => cartReload.future);

      await tapConfirm(tester);

      expect(cartReload.isCompleted, isFalse);
      verify(() => cart.getCart()).called(1);
      expect(find.byType(OrderPlacedScreen), findsOneWidget);
      expect(currentLocation(container), '/orders/o-1/placed');

      cartReload.complete(quote);
      await tester.pumpAndSettle();
    });

    testWidgets('retry snackbar: leaving M14 hides it, and its action after '
        'back does nothing (P4 C6, C3 review suggestion 3)', (tester) async {
      stubPlace(() async => throw const CheckoutOtherFailure(NetworkFailure()));
      await openCheckout(tester);
      await tapConfirm(tester);
      final snack = find.byKey(const Key('checkout-retry-snack'));
      expect(snack, findsOneWidget);
      final retry = tester
          .widget<SnackBarAction>(
            find.descendant(of: snack, matching: find.byType(SnackBarAction)),
          )
          .onPressed;

      await tester.tap(find.byType(BackButton));
      await tester.pumpAndSettle();
      expect(find.byType(CartScreen), findsOneWidget);
      expect(snack, findsNothing);

      // The action of a snackbar that outlived M14.
      retry();
      await tester.pumpAndSettle();

      expect(tester.takeException(), isNull);
      expect(keys, ['key-1']);
      expect(find.byType(CartScreen), findsOneWidget);
    });

    testWidgets('price_changed dialog dismissed (barrier): M14 stays with the '
        'new total; confirm sends it with a new key (P4 C6, C3 review '
        'suggestion 6)', (tester) async {
      var calls = 0;
      stubPlace(() async {
        if (++calls == 1) {
          throw CheckoutPriceChanged(checkoutQuote(total: 8000));
        }
        return testPlacedOrder;
      });
      final container = await openCheckout(tester);
      await tapConfirm(tester);
      expect(find.byKey(const Key('price-changed-dialog')), findsOneWidget);

      await tester.tapAt(const Offset(5, 5));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('price-changed-dialog')), findsNothing);
      expect(find.byType(CheckoutScreen), findsOneWidget);
      expect(find.text('تأكيد الطلب · 80.00 ج.م'), findsOneWidget);
      expect(inputs, hasLength(1));

      await tapConfirm(tester);

      expect(inputs.map((i) => i.expectedTotal), [7684, 8000]);
      expect(keys, ['key-1', 'key-2']);
      expect(currentLocation(container), '/orders/o-1/placed');
    });

    testWidgets('notes: limit and counter in UTF-16 code units, as the API '
        'counts (emoji = 2) (P4 C6)', (tester) async {
      stubPlace(() async => testPlacedOrder);
      await openCheckout(tester);
      final field = find.byKey(const Key('checkout-notes'));
      String counter() =>
          tester.widget<TextField>(field).decoration!.counterText!;
      String text() => tester.widget<TextField>(field).controller!.text;

      await tester.enterText(field, '😀');
      await tester.pump();
      expect(counter(), '2/300');
      expect(find.text('2/300'), findsOneWidget);

      // 299 + 2 = 301 > 300: the emoji is not split, it is dropped.
      await tester.enterText(field, '${'ب' * 299}😀');
      await tester.pump();
      expect(text(), 'ب' * 299);
      expect(counter(), '299/300');

      final exact = '${'ب' * 298}😀';
      await tester.enterText(field, exact);
      await tester.pump();
      expect(counter(), '300/300');
      await tapConfirm(tester);

      expect(inputs.single.notes, exact);
      expect(inputs.single.notes!.length, 300);
    });

    testWidgets('a double tap sends one request', (tester) async {
      final pending = Completer<PlacedOrder>();
      stubPlace(() => pending.future);
      await openCheckout(tester);

      final button = find.byKey(const Key('checkout-confirm'));
      await tester.tap(button);
      await tester.tap(button, warnIfMissed: false);
      await tester.pump();
      expect(confirm(tester).onPressed, isNull);
      await tester.tap(button, warnIfMissed: false);
      pending.complete(testPlacedOrder);
      await tester.pumpAndSettle();

      expect(keys, ['key-1']);
    });
  });

  group('over the fake HTTP adapter (AC 5)', () {
    testWidgets('body, Idempotency-Key (UUID v4); a timeout then retry '
        'reuses the key; a changed note gets a new one', (tester) async {
      var calls = 0;
      final adapter = FakeHttpClientAdapter((options) async {
        // Two timeouts, then 201.
        if (++calls <= 2) {
          throw DioException.receiveTimeout(
            timeout: const Duration(seconds: 30),
            requestOptions: options,
          );
        }
        return textResponse(
          jsonEncode({
            'orderId': 'o-1',
            'orderNumber': 'ZB-260042',
            'status': 'Pending',
            'total': 7684,
          }),
          status: 201,
          contentType: 'application/json',
        );
      });
      final dio = createDio(
        Uri.parse('http://localhost:5080'),
        InMemoryTokenStore(accessToken: 'tok'),
        refresher: FakeSessionRefresher(),
      )..httpClientAdapter = adapter;
      tallView(tester);
      final container = await pumpCheckoutAt(
        tester,
        AppRoutes.cart,
        checkout: ApiCheckoutRepository(ZebdaApiClient(dio)),
        cart: cart,
        uuidKeys: true,
      );
      await openCheckoutFromCart(tester);

      Future<void> confirmAndDismiss() async {
        await tapConfirm(tester);
        ScaffoldMessenger.of(tester.element(find.byType(CheckoutScreen)))
            .removeCurrentSnackBar();
        await tester.pumpAndSettle();
      }

      await confirmAndDismiss();
      await confirmAndDismiss();
      await tester.enterText(
        find.byKey(const Key('checkout-notes')),
        'اتصل قبل ما توصل',
      );
      await tester.pump();
      await tapConfirm(tester);

      final requests = adapter.requests;
      expect(requests, hasLength(3));
      final sent = [for (final r in requests) r.headers['Idempotency-Key']];
      final uuidV4 = RegExp(
        r'^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-'
        r'[0-9a-f]{12}$',
      );
      expect(sent.every((k) => uuidV4.hasMatch(k as String)), isTrue);
      expect(sent[1], sent[0]);
      expect(sent[2], isNot(sent[0]));
      Map<String, Object?> body(RequestOptions r) {
        final data = r.data;
        return (data is String ? jsonDecode(data) : data)
            as Map<String, Object?>;
      }

      expect(body(requests.first), {
        'addressId': 'a-1',
        'useCredit': true,
        'expectedTotal': 7684,
      });
      expect(body(requests.last), {
        'addressId': 'a-1',
        'useCredit': true,
        'notes': 'اتصل قبل ما توصل',
        'expectedTotal': 7684,
      });
      expect(requests.first.uri.path, '/api/v1/orders');
      expect(currentLocation(container), '/orders/o-1/placed');
    });
  });

  group('layout (AC 13)', () {
    testWidgets('no overflow at 320 dp and text scale 2.0, incl. the sheet '
        'and the price dialog', (tester) async {
      useSmallScreenLargeText(tester);
      stubPlace(
        () async => throw CheckoutPriceChanged(checkoutQuote(total: 8000)),
      );
      await pumpCheckoutAt(
        tester,
        AppRoutes.cart,
        checkout: checkout,
        cart: cart,
      );
      await openCheckoutFromCart(tester);

      expect(tester.takeException(), isNull);
      await tester.scrollUntilVisible(
        find.text('منتج واحد'),
        200,
        scrollable: find
            .descendant(
              of: find.byKey(const Key('checkout-list')),
              matching: find.byType(Scrollable),
            )
            .first,
      );
      await tester.pumpAndSettle();
      await tester.tap(find.text('منتج واحد'));
      await tester.pumpAndSettle();
      await tester.drag(
        find.byKey(const Key('checkout-list')),
        const Offset(0, -2000),
      );
      await tester.pumpAndSettle();
      expect(tester.takeException(), isNull);

      await tester.drag(
        find.byKey(const Key('checkout-list')),
        const Offset(0, 2000),
      );
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('checkout-change-address')));
      await tester.pumpAndSettle();
      expect(tester.takeException(), isNull);
      await tester.tapAt(const Offset(10, 10));
      await tester.pumpAndSettle();

      await tester.tap(find.byKey(const Key('checkout-confirm')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('price-changed-dialog')), findsOneWidget);
      expect(tester.takeException(), isNull);
    });

    testWidgets('targets are 48 dp and labelled', (tester) async {
      await openCheckout(tester);

      await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
      await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));

      await tester.tap(find.byKey(const Key('checkout-change-address')));
      await tester.pumpAndSettle();
      await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
      await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
    });
  });

  testWidgets('M14 opened directly: a cart problem goes to the cart tab', (
    tester,
  ) async {
    stubPlace(
      () async => throw const CheckoutCartProblem(
        code: 'checkout.cart_has_issues',
        title: 'راجع السلة',
      ),
    );
    tallView(tester);
    final container = await pumpCheckoutAt(
      tester,
      AppRoutes.checkout,
      checkout: checkout,
      cart: cart,
    );
    expect(find.byType(CheckoutScreen), findsOneWidget);

    await tapConfirm(tester);

    expect(currentLocation(container), '/cart');
    container.read(routerProvider);
  });
}
