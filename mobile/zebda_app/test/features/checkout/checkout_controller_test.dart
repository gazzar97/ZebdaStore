import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/cart/presentation/cart_controller.dart';
import 'package:zebda_app/features/checkout/domain/checkout.dart';
import 'package:zebda_app/features/checkout/presentation/checkout_controller.dart';
import 'package:zebda_app/features/profile/presentation/profile_providers.dart';

import '../../support/cart_fakes.dart';
import '../../support/checkout_fakes.dart';
import '../../support/mocks.dart';

class _Customer extends AuthController {
  @override
  AuthState build() => const Authenticated(
    customerId: 'c-1',
    profileComplete: true,
    passwordSet: true,
  );
}

/// P4 C3 / AC 4–5: M14 load, idempotency-key lifecycle, failure mapping
/// and single flight.
void main() {
  late MockCartRepository cart;
  late MockProfileRepository profile;
  late MockCheckoutRepository checkout;
  late ProviderContainer container;

  /// Keys sent with each `placeOrder`, in order.
  late List<String> keys;

  /// Inputs sent with each `placeOrder`, in order.
  late List<PlaceOrderInput> inputs;

  setUpAll(registerCheckoutFallbacks);

  setUp(() {
    cart = MockCartRepository();
    stubCart(cart, checkoutQuote());
    profile = MockProfileRepository();
    when(() => profile.listAddresses())
        .thenAnswer((_) async => testAddresses());
    checkout = MockCheckoutRepository();
    keys = [];
    inputs = [];
    container = ProviderContainer(
      overrides: [
        authControllerProvider.overrideWith(_Customer.new),
        cartRepositoryProvider.overrideWithValue(cart),
        profileRepositoryProvider.overrideWithValue(profile),
        checkoutRepositoryProvider.overrideWithValue(checkout),
        idempotencyKeyFactoryProvider.overrideWithValue(sequentialKeys()),
      ],
    );
    addTearDown(container.dispose);
    final cartSub = container.listen(cartControllerProvider, (_, _) {});
    addTearDown(cartSub.close);
  });

  /// Answers every `placeOrder` with [answer] and records key and input.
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

  Future<CheckoutState> load() async {
    await container.read(cartControllerProvider.future);
    final sub = container.listen(checkoutControllerProvider, (_, _) {});
    addTearDown(sub.close);
    return container.read(checkoutControllerProvider.future);
  }

  CheckoutController notifier() =>
      container.read(checkoutControllerProvider.notifier);
  CheckoutState state() => container.read(checkoutControllerProvider).value!;

  /// `placeOrder`, returning the thrown failure (or `null`).
  Future<CheckoutFailure?> attempt() async {
    try {
      await notifier().placeOrder();
      return null;
    } on CheckoutFailure catch (failure) {
      return failure;
    }
  }

  group('load', () {
    test(
      'default address preselected; fresh quote with the cart code',
      () async {
        await container.read(cartControllerProvider.future);
        await container
            .read(cartControllerProvider.notifier)
            .applyPromo('ZEBDA10');
        clearInteractions(cart);

        final loaded = await load();

        verify(() => cart.quote(promoCode: 'ZEBDA10')).called(1);
        expect(loaded.address?.id, 'a-1');
        expect(loaded.addresses.map((a) => a.id), ['a-2', 'a-1']);
        expect(loaded.quote.total, 7684);
        expect(loaded.canPlace, isTrue);
        expect(loaded.notes, isEmpty);
      },
    );

    test('without a code the quote is asked without one', () async {
      await load();
      verify(() => cart.quote(promoCode: null)).called(1);
    });

    test('no default: the first address', () async {
      when(() => profile.listAddresses())
          .thenAnswer((_) async => [testAddress(id: 'a-9', isDefault: false)]);
      expect((await load()).address?.id, 'a-9');
    });

    test('no address: nothing selected, nothing sent', () async {
      when(() => profile.listAddresses()).thenAnswer((_) async => const []);
      stubPlace(() async => testPlacedOrder);

      final loaded = await load();

      expect(loaded.address, isNull);
      expect(loaded.canPlace, isFalse);
      expect(await notifier().placeOrder(), isNull);
      verifyNever(
        () => checkout.placeOrder(
          any(),
          idempotencyKey: any(named: 'idempotencyKey'),
        ),
      );
    });

    test('canCheckout false -> CheckoutNotReady (D12)', () async {
      when(() => cart.quote(promoCode: any(named: 'promoCode')))
          .thenAnswer((_) async => checkoutQuote(canCheckout: false));

      await expectLater(load(), throwsA(isA<CheckoutNotReady>()));
    });

    test('a failing quote is the error state', () async {
      when(() => cart.quote(promoCode: any(named: 'promoCode')))
          .thenThrow(const NetworkFailure());

      await expectLater(load(), throwsA(isA<NetworkFailure>()));
    });
  });

  group('placeOrder', () {
    test('sends the selected address, the shown total as expectedTotal, the '
        'cart code and trimmed notes; reloads the cart', () async {
      await container.read(cartControllerProvider.future);
      await container
          .read(cartControllerProvider.notifier)
          .applyPromo('ZEBDA10');
      stubPlace(() async => testPlacedOrder);
      await load();
      notifier().setNotes('  الدور التالت  ');
      clearInteractions(cart);

      final placed = await notifier().placeOrder();

      expect(placed, same(testPlacedOrder));
      expect(
        inputs.single,
        const PlaceOrderInput(
          addressId: 'a-1',
          expectedTotal: 7684,
          promoCode: 'ZEBDA10',
          notes: 'الدور التالت',
        ),
      );
      expect(keys.single, 'key-1');
      verify(() => cart.quote(promoCode: 'ZEBDA10')).called(1);
      expect(state().isPlacing, isFalse);
    });

    test('blank notes are sent as null', () async {
      stubPlace(() async => testPlacedOrder);
      await load();
      notifier().setNotes('   ');

      await notifier().placeOrder();

      expect(inputs.single.notes, isNull);
      expect(inputs.single.promoCode, isNull);
    });

    test('isPlacing while the request runs', () async {
      final pending = Completer<PlacedOrder>();
      stubPlace(() => pending.future);
      await load();

      final future = notifier().placeOrder();
      expect(state().isPlacing, isTrue);
      expect(state().canPlace, isFalse);
      pending.complete(testPlacedOrder);
      await future;

      expect(state().isPlacing, isFalse);
    });

    test('a second confirm while one is in flight sends nothing', () async {
      final pending = Completer<PlacedOrder>();
      stubPlace(() => pending.future);
      await load();

      final first = notifier().placeOrder();
      final second = await notifier().placeOrder();
      pending.complete(testPlacedOrder);

      expect(second, isNull);
      expect(await first, same(testPlacedOrder));
      expect(keys, ['key-1']);
    });

    test(
      'selectAddress: a known one is selected, a new one is added',
      () async {
        await load();

        notifier().selectAddress(testAddresses().first);
        expect(state().address?.id, 'a-2');
        expect(state().addresses, hasLength(2));

        notifier().selectAddress(testAddress(id: 'a-3', isDefault: false));
        expect(state().address?.id, 'a-3');
        expect(state().addresses.map((a) => a.id), ['a-2', 'a-1', 'a-3']);
      },
    );
  });

  group('idempotency key', () {
    test('a timeout then a retry of the same body: same key', () async {
      var calls = 0;
      stubPlace(() async {
        if (++calls == 1) {
          throw const CheckoutOtherFailure(NetworkFailure());
        }
        return testPlacedOrder;
      });
      await load();

      expect(await attempt(), isA<CheckoutOtherFailure>());
      expect(await attempt(), isNull);

      expect(keys, ['key-1', 'key-1']);
    });

    test('a 5xx then a retry: same key', () async {
      var calls = 0;
      stubPlace(() async {
        if (++calls == 1) {
          throw const CheckoutOtherFailure(
            ApiProblem(status: 500, code: 'common.internal_error', title: 't'),
          );
        }
        return testPlacedOrder;
      });
      await load();

      await attempt();
      await attempt();

      expect(keys, ['key-1', 'key-1']);
    });

    test(
      'after a network failure, changed notes or address: new key',
      () async {
        stubPlace(
          () async => throw const CheckoutOtherFailure(NetworkFailure()),
        );
        await load();

        await attempt();
        notifier().setNotes('اتصل قبل ما توصل');
        await attempt();
        await attempt();
        notifier().selectAddress(testAddresses().first);
        await attempt();

        expect(keys, ['key-1', 'key-2', 'key-2', 'key-3']);
        expect(inputs[1].notes, 'اتصل قبل ما توصل');
        expect(inputs[3].addressId, 'a-2');
      },
    );

    test('any other answer discards the key', () async {
      final answers = <CheckoutFailure>[
        const CheckoutOtherFailure(
          ApiProblem(status: 429, code: 'common.rate_limited', title: 't'),
        ),
        const CheckoutAddressInvalid('m'),
        const CheckoutCartProblem(code: 'checkout.cart_has_issues', title: 't'),
        const CheckoutOtherFailure(UnexpectedFailure()),
      ];
      var calls = 0;
      stubPlace(() async {
        final index = calls++;
        if (index < answers.length) {
          throw answers[index];
        }
        return testPlacedOrder;
      });
      await load();

      for (var i = 0; i <= answers.length; i++) {
        await attempt();
      }

      expect(keys, ['key-1', 'key-2', 'key-3', 'key-4', 'key-5']);
    });

    test('after a success the next order gets a new key', () async {
      stubPlace(() async => testPlacedOrder);
      await load();

      await notifier().placeOrder();
      await notifier().placeOrder();

      expect(keys, ['key-1', 'key-2']);
    });
  });

  group('failures', () {
    test('price_changed: the summary shows the new quote; confirming again '
        'sends the new total with a new key', () async {
      var calls = 0;
      stubPlace(() async {
        if (++calls == 1) {
          throw CheckoutPriceChanged(checkoutQuote(total: 8000));
        }
        return testPlacedOrder;
      });
      await load();

      expect(await attempt(), isA<CheckoutPriceChanged>());
      expect(state().quote.total, 8000);
      await attempt();

      expect(inputs.map((i) => i.expectedTotal), [7684, 8000]);
      expect(keys, ['key-1', 'key-2']);
    });

    test('address invalid: message on the state, cleared by selecting an '
        'address and by the next attempt', () async {
      stubPlace(
        () async => throw const CheckoutAddressInvalid('العنوان غير موجود'),
      );
      await load();

      await attempt();
      expect(state().addressError, 'العنوان غير موجود');
      notifier().selectAddress(testAddresses().first);
      expect(state().addressError, isNull);
      await attempt();
      expect(state().addressError, 'العنوان غير موجود');
    });

    for (final failure in <CheckoutFailure>[
      const CheckoutCartProblem(code: 'checkout.cart_has_issues', title: 't'),
      const CheckoutAlreadyPlaced(code: 'checkout.cart_empty', title: 't'),
    ]) {
      test('${failure.runtimeType}: the cart is reloaded before the failure '
          'is thrown', () async {
        stubPlace(() async => throw failure);
        await load();
        clearInteractions(cart);

        expect(await attempt(), same(failure));

        verify(() => cart.getCart()).called(1);
      });
    }

    test('other failures do not reload the cart', () async {
      stubPlace(() async => throw const CheckoutOtherFailure(NetworkFailure()));
      await load();
      clearInteractions(cart);

      await attempt();

      verifyNever(() => cart.getCart());
      verifyNever(() => cart.quote(promoCode: any(named: 'promoCode')));
    });

    test('backToCart reloads the cart', () async {
      await load();
      clearInteractions(cart);

      await notifier().backToCart();

      verify(() => cart.getCart()).called(1);
    });
  });
}
