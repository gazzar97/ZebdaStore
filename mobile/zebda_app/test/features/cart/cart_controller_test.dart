import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/cart/domain/cart.dart';
import 'package:zebda_app/features/cart/presentation/cart_controller.dart';

import '../../support/cart_fakes.dart';

/// Auth session driven by the test (the cart only reads `authController`).
class _FakeAuth extends AuthController {
  _FakeAuth(this._initial);

  final AuthState _initial;

  @override
  AuthState build() => _initial;

  void emit(AuthState next) => state = next;
}

const _customer = Authenticated(
  customerId: 'c-1',
  profileComplete: true,
  passwordSet: true,
);

/// P3 AC 5: serialised actions, one quote per action with the current promo
/// code, failures re-quote, logout resets.
void main() {
  late MockCartRepository cart;
  late _FakeAuth auth;
  late ProviderContainer container;

  const outOfStock = ApiProblem(
    status: 409,
    code: 'cart.item_out_of_stock',
    title: 'الكمية المطلوبة غير متوفرة حالياً',
  );

  ProviderContainer make({AuthState initial = _customer}) {
    auth = _FakeAuth(initial);
    container = ProviderContainer(
      overrides: [
        authControllerProvider.overrideWith(() => auth),
        cartRepositoryProvider.overrideWithValue(cart),
      ],
    );
    addTearDown(container.dispose);
    final sub = container.listen(cartControllerProvider, (_, _) {});
    addTearDown(sub.close);
    return container;
  }

  CartController notifier() => container.read(cartControllerProvider.notifier);
  AsyncValue<CartState> read() => container.read(cartControllerProvider);
  Future<CartState> loaded() => container.read(cartControllerProvider.future);

  setUp(() {
    cart = MockCartRepository();
    stubCart(cart, testQuote(promoCode: null));
    // Like the API: a quote with a code reports that code's outcome.
    when(() => cart.quote(promoCode: any(named: 'promoCode')))
        .thenAnswer((call) async {
          final code = call.namedArguments[#promoCode] as String?;
          return testQuote(
            promoCode: code == null
                ? null
                : PromoCodeResult(
                    code: code.toUpperCase(),
                    status: PromoCodeStatus.applied,
                    message: 'تم تطبيق كود الخصم',
                  ),
          );
        });
  });

  group('session', () {
    test('signed in with a complete profile: GET /cart', () async {
      make();

      final state = await loaded();

      expect(state.lineCount, 2);
      expect(state.promoCode, isNull);
      expect(state.isBusy, isFalse);
      verify(() => cart.getCart()).called(1);
    });

    test('signed out or incomplete profile: empty, no request', () async {
      for (final initial in const [
        AuthUnknown(),
        Unauthenticated(),
        Authenticated(
          customerId: 'c-1',
          profileComplete: false,
          passwordSet: true,
        ),
      ]) {
        make(initial: initial);
        final state = await loaded();

        expect(state.lineCount, 0);
        expect(state.quote, same(CartQuote.none));
        expect(await notifier().load(), same(CartAction.ignored));
      }
      verifyNever(() => cart.getCart());
    });

    test('loads when the session starts (splash/login)', () async {
      make(initial: const AuthUnknown());
      await loaded();
      verifyNever(() => cart.getCart());

      auth.emit(_customer);
      final state = await loaded();

      expect(state.lineCount, 2);
      verify(() => cart.getCart()).called(1);
    });

    test('logout resets the state and the promo code', () async {
      make();
      await loaded();
      await notifier().applyPromo('ZEBDA10');
      expect(read().value!.promoCode, 'ZEBDA10');

      auth.emit(const Unauthenticated(signedOut: true));
      final state = await loaded();

      expect(state.lineCount, 0);
      expect(state.promoCode, isNull);

      auth.emit(_customer);
      await loaded();
      clearInteractions(cart);
      await notifier().load();
      verify(() => cart.getCart()).called(1);
      verifyNever(() => cart.quote(promoCode: any(named: 'promoCode')));
    });

    test('an action in flight during logout never writes the old cart '
        'back', () async {
      make();
      await loaded();
      final pending = Completer<void>();
      when(() => cart.setQuantity(any(), any()))
          .thenAnswer((_) => pending.future);

      final action = notifier().setQuantity('v-1', 3);
      auth.emit(const Unauthenticated(signedOut: true));
      await loaded();
      pending.complete();

      expect(await action, same(CartAction.ignored));
      expect(read().value!.lineCount, 0);
    });
  });

  group('actions', () {
    test('setQuantity: PUT then one quote; busy meanwhile', () async {
      make();
      await loaded();
      final pending = Completer<void>();
      when(() => cart.setQuantity(any(), any()))
          .thenAnswer((_) => pending.future);

      final action = notifier().setQuantity('v-1', 3);
      expect(read().value!.isBusy, isTrue);
      pending.complete();
      final result = await action;

      expect(result.isSuccess, isTrue);
      expect(read().value!.isBusy, isFalse);
      // Session start, then the PUT, then exactly one re-quote.
      verifyInOrder([
        () => cart.getCart(),
        () => cart.setQuantity('v-1', 3),
        () => cart.getCart(),
      ]);
      verifyNoMoreInteractions(cart);
    });

    test('actions never overlap: a second tap while one is in flight is '
        'ignored', () async {
      make();
      await loaded();
      final pending = Completer<void>();
      when(() => cart.setQuantity(any(), any()))
          .thenAnswer((_) => pending.future);

      final first = notifier().setQuantity('v-1', 3);
      final second = await notifier().setQuantity('v-1', 4);
      final third = await notifier().remove('v-1');
      final fourth = await notifier().applyPromo('X');
      final fifth = await notifier().load();
      pending.complete();
      await first;

      for (final ignored in [second, third, fourth, fifth]) {
        expect(ignored, same(CartAction.ignored));
        expect(ignored.ran, isFalse);
      }
      verify(() => cart.setQuantity('v-1', 3)).called(1);
      verifyNever(() => cart.setQuantity('v-1', 4));
      verifyNever(() => cart.remove(any()));
      verify(() => cart.getCart()).called(2);
    });

    test('actions during the first load are ignored', () async {
      final first = Completer<CartQuote>();
      when(() => cart.getCart()).thenAnswer((_) => first.future);
      make();

      expect(await notifier().setQuantity('v-1', 2), same(CartAction.ignored));
      first.complete(testQuote());
      await loaded();
      verifyNever(() => cart.setQuantity(any(), any()));
    });

    test('every action re-quotes with the current promo code', () async {
      make();
      await loaded();

      await notifier().applyPromo('  zebda10 ');
      verify(() => cart.quote(promoCode: 'zebda10')).called(1);
      expect(read().value!.promoCode, 'zebda10');

      await notifier().setQuantity('v-1', 3);
      await notifier().remove('v-2');
      await notifier().clear();
      await notifier().load();

      verify(() => cart.quote(promoCode: 'zebda10')).called(4);
      verify(() => cart.getCart()).called(1); // only the session start
      verify(() => cart.clear()).called(1);
    });

    test('a quote without promoCode for a sent code drops the code '
        '(P4 C3, AC 3)', () async {
      make();
      await loaded();
      when(() => cart.quote(promoCode: any(named: 'promoCode')))
          .thenAnswer((_) async => testQuote(promoCode: null));

      await notifier().applyPromo('ZEBDA10');

      expect(read().value!.promoCode, isNull);
      clearInteractions(cart);
      await notifier().load();
      verify(() => cart.getCart()).called(1);
      verifyNever(() => cart.quote(promoCode: any(named: 'promoCode')));
    });

    test('removePromo re-quotes without a code (GET /cart)', () async {
      make();
      await loaded();
      await notifier().applyPromo('ZEBDA10');
      clearInteractions(cart);

      final result = await notifier().removePromo();

      expect(result.isSuccess, isTrue);
      expect(read().value!.promoCode, isNull);
      verify(() => cart.getCart()).called(1);
      verifyNever(() => cart.quote(promoCode: any(named: 'promoCode')));
    });

    test('a blank code is ignored', () async {
      make();
      await loaded();

      expect(await notifier().applyPromo('   '), same(CartAction.ignored));
      verifyNever(() => cart.quote(promoCode: any(named: 'promoCode')));
    });

    test('409 cart.item_out_of_stock: the failure is returned and the cart '
        'is re-quoted', () async {
      make();
      await loaded();
      when(() => cart.setQuantity(any(), any())).thenThrow(outOfStock);
      final updated = testQuote(lines: [testLine()], promoCode: null);
      when(() => cart.getCart()).thenAnswer((_) async => updated);

      final result = await notifier().setQuantity('v-1', 9);

      expect(result.ran, isTrue);
      expect(result.isSuccess, isFalse);
      expect(result.failure, same(outOfStock));
      expect(read().value!.quote, same(updated));
      expect(read().value!.isBusy, isFalse);
    });

    test('a failed quote keeps the last quote; a failed code is not '
        'kept', () async {
      make();
      final before = await loaded();
      when(() => cart.quote(promoCode: any(named: 'promoCode')))
          .thenThrow(const NetworkFailure());

      final result = await notifier().applyPromo('ZEBDA10');

      expect(result.failure, isA<NetworkFailure>());
      expect(read().value!.quote, same(before.quote));
      expect(read().value!.promoCode, isNull);
      expect(read().value!.isBusy, isFalse);
      clearInteractions(cart);
      await notifier().load();
      verify(() => cart.getCart()).called(1);
    });

    test('first load failure is the provider error; load() retries', () async {
      var calls = 0;
      when(() => cart.getCart()).thenAnswer((_) async {
        calls++;
        if (calls == 1) {
          throw const NetworkFailure();
        }
        return testQuote();
      });
      make();
      await expectLater(loaded(), throwsA(isA<NetworkFailure>()));
      expect(read().hasError, isTrue);

      final result = await notifier().load();

      expect(result.isSuccess, isTrue);
      expect(read().value!.lineCount, 2);
    });

    test('a retry that fails again stays an error', () async {
      when(() => cart.getCart()).thenThrow(const NetworkFailure());
      make();
      await expectLater(loaded(), throwsA(isA<NetworkFailure>()));

      final result = await notifier().load();

      expect(result.failure, isA<NetworkFailure>());
      expect(read().hasError, isTrue);
      expect(read().hasValue, isFalse);
    });

    test('a failed session-start load is an error, not the previous '
        '(signed-out) cart; retries keep it an error', () async {
      when(() => cart.getCart()).thenThrow(const NetworkFailure());
      make(initial: const AuthUnknown());
      await loaded();
      auth.emit(_customer);
      await expectLater(loaded(), throwsA(isA<NetworkFailure>()));
      expect(read().hasError, isTrue);

      final pending = Completer<CartQuote>();
      when(() => cart.getCart()).thenAnswer((_) => pending.future);
      final retry = notifier().load();
      expect(read().isLoading, isTrue);
      pending.completeError(const NetworkFailure());
      final result = await retry;

      expect(result.failure, isA<NetworkFailure>());
      expect(read().hasError, isTrue);
      expect(read().isLoading, isFalse);
    });

    test('add sets quantity 1', () async {
      make();
      await loaded();

      final result = await notifier().add('v-9');

      expect(result.isSuccess, isTrue);
      verify(() => cart.setQuantity('v-9', 1)).called(1);
    });

    test('add with no loaded quote fetches first and leaves a line already '
        'in the cart unchanged', () async {
      var calls = 0;
      when(() => cart.getCart()).thenAnswer((_) async {
        calls++;
        if (calls == 1) {
          throw const NetworkFailure();
        }
        return testQuote();
      });
      make();
      await expectLater(loaded(), throwsA(isA<NetworkFailure>()));

      final inCart = await notifier().add('v-1');
      expect(inCart.isSuccess, isTrue);
      verifyNever(() => cart.setQuantity(any(), any()));
      expect(read().value!.lineCount, 2);
    });

    test('add with no loaded quote adds a variant that is not in the '
        'cart', () async {
      var calls = 0;
      when(() => cart.getCart()).thenAnswer((_) async {
        calls++;
        if (calls == 1) {
          throw const NetworkFailure();
        }
        return testQuote();
      });
      make();
      await expectLater(loaded(), throwsA(isA<NetworkFailure>()));

      await notifier().add('v-new');
      verify(() => cart.setQuantity('v-new', 1)).called(1);
    });

    test('CartAction.failed carries the failure', () {
      const failure = NetworkFailure();
      const action = CartAction.failed(failure);
      expect(action.ran, isTrue);
      expect(action.isSuccess, isFalse);
      expect(CartAction.succeeded.isSuccess, isTrue);
      expect(CartAction.ignored.isSuccess, isFalse);
    });
  });
}
