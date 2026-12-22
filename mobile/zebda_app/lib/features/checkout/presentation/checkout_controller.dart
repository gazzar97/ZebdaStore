import 'dart:async';

import 'package:riverpod_annotation/riverpod_annotation.dart';
import 'package:uuid/uuid.dart';

import '../../../core/api/api_client_provider.dart';
import '../../../core/state/no_retry.dart';
import '../../cart/domain/cart.dart';
import '../../cart/presentation/cart_controller.dart';
import '../../profile/data/profile_repository_provider.dart';
import '../../profile/domain/profile.dart';
import '../data/api_checkout_repository.dart';
import '../domain/checkout.dart';

part 'checkout_controller.g.dart';

@Riverpod(keepAlive: true)
CheckoutRepository checkoutRepository(Ref ref) =>
    ApiCheckoutRepository(ref.watch(apiClientProvider));

/// New `Idempotency-Key` values (UUID v4); replaced in tests.
@Riverpod(keepAlive: true)
String Function() idempotencyKeyFactory(Ref ref) => const Uuid().v4;

/// M14 opened while the fresh quote cannot be checked out (the cart changed
/// since M09, 07 v1.9): the screen goes back to the cart.
final class CheckoutNotReady implements Exception {
  const CheckoutNotReady();
}

/// What M14 shows: the customer's addresses, the selected one, the notes,
/// the quote on screen and the place-order progress.
final class CheckoutState {
  const CheckoutState({
    required this.addresses,
    required this.quote,
    this.address,
    this.notes = '',
    this.isPlacing = false,
    this.addressError,
  });

  /// As returned by the API (default first), plus addresses added from M14.
  final List<Address> addresses;

  /// The delivery address, or `null` when the customer has none.
  final Address? address;
  final String notes;

  /// The quote whose `total` is shown and sent as `expectedTotal`.
  final CartQuote quote;
  final bool isPlacing;

  /// The API's `errors.addressId` message after a `400`.
  final String? addressError;

  bool get canPlace => address != null && !isPlacing;

  CheckoutState copyWith({
    List<Address>? addresses,
    Address? address,
    String? notes,
    CartQuote? quote,
    bool? isPlacing,
    (String?,)? addressError,
  }) => CheckoutState(
    addresses: addresses ?? this.addresses,
    address: address ?? this.address,
    notes: notes ?? this.notes,
    quote: quote ?? this.quote,
    isPlacing: isPlacing ?? this.isPlacing,
    addressError: addressError == null ? this.addressError : addressError.$1,
  );
}

/// M14 checkout (07 v1.9). Loads the addresses (default preselected) and a
/// fresh quote with the cart's promo code; places the order with the
/// shown quote's `total` as `expectedTotal`. Auto-disposed: opening M14
/// always loads fresh.
///
/// **Idempotency key** (06 §1, §2.5): created on the first confirm; reused
/// only for a retry of the same body after a network failure, timeout or
/// `5xx`; discarded after any other answer; a body with another address,
/// notes, code or `expectedTotal` gets a new key. One request at a time: a
/// second confirm while one is in flight does nothing.
@Riverpod(retry: noRetry)
class CheckoutController extends _$CheckoutController {
  /// The cart's promo code when M14 opened (sent with the order).
  String? _promoCode;
  String? _key;
  PlaceOrderInput? _keyInput;
  bool _placing = false;

  @override
  Future<CheckoutState> build() async {
    _promoCode = ref.read(cartControllerProvider).value?.promoCode;
    _key = null;
    _keyInput = null;
    _placing = false;
    final results = await Future.wait<Object>([
      ref.read(profileRepositoryProvider).listAddresses(),
      ref.read(cartRepositoryProvider).quote(promoCode: _promoCode),
    ]);
    final addresses = results[0] as List<Address>;
    final quote = results[1] as CartQuote;
    if (!quote.canCheckout) {
      throw const CheckoutNotReady();
    }
    return CheckoutState(
      addresses: addresses,
      address:
          addresses.where((a) => a.isDefault).firstOrNull ??
          addresses.firstOrNull,
      quote: quote,
    );
  }

  /// Selects [address]; one created from M14 is added to the list.
  void selectAddress(Address address) {
    final current = state.value;
    if (current == null || current.isPlacing) {
      return;
    }
    final known = current.addresses.any((a) => a.id == address.id);
    state = AsyncData(
      current.copyWith(
        addresses: known ? null : [...current.addresses, address],
        address: address,
        addressError: (null,),
      ),
    );
  }

  void setNotes(String notes) {
    final current = state.value;
    if (current != null) {
      state = AsyncData(current.copyWith(notes: notes));
    }
  }

  /// `POST /orders` with the shown quote's `total`. Returns the placed
  /// order (the cart reload is started, not awaited), or `null` when nothing was sent
  /// (a request is in flight, no address, not loaded). Throws
  /// [CheckoutFailure]; before that it updates the state (the problem's
  /// quote after `checkout.price_changed`, the address message after a
  /// `400`) and reloads the cart when the customer goes back to it or to
  /// M17.
  Future<PlacedOrder?> placeOrder() async {
    final current = state.value;
    final address = current?.address;
    if (_placing || current == null || address == null) {
      return null;
    }
    final notes = current.notes.trim();
    final input = PlaceOrderInput(
      addressId: address.id,
      expectedTotal: current.quote.total,
      promoCode: _promoCode,
      notes: notes.isEmpty ? null : notes,
    );
    final key = _key != null && _keyInput == input
        ? _key!
        : ref.read(idempotencyKeyFactoryProvider)();
    _key = key;
    _keyInput = input;
    _placing = true;
    state = AsyncData(current.copyWith(isPlacing: true, addressError: (null,)));
    try {
      final placed = await ref
          .read(checkoutRepositoryProvider)
          .placeOrder(input, idempotencyKey: key);
      _discardKey();
      // Not awaited: M16 opens at once; the cart (now empty) reloads in the
      // background (C3 review suggestion 2).
      unawaited(_reloadCart());
      return placed;
    } on CheckoutFailure catch (failure) {
      if (failure is! CheckoutOtherFailure || !failure.isRetryable) {
        _discardKey();
      }
      _update(
        (s) => switch (failure) {
          CheckoutPriceChanged(:final quote) => s.copyWith(quote: quote),
          CheckoutAddressInvalid(:final message) => s.copyWith(
            addressError: (message,),
          ),
          _ => s,
        },
      );
      if (failure is CheckoutCartProblem || failure is CheckoutAlreadyPlaced) {
        await _reloadCart();
      }
      rethrow;
    } finally {
      _placing = false;
      _update((s) => s.copyWith(isPlacing: false));
    }
  }

  /// «Back to the cart» from the price-changed dialog: reloads the cart.
  Future<void> backToCart() => _reloadCart();

  void _discardKey() {
    _key = null;
    _keyInput = null;
  }

  Future<void> _reloadCart() async {
    if (ref.mounted) {
      await ref.read(cartControllerProvider.notifier).load();
    }
  }

  void _update(CheckoutState Function(CheckoutState) change) {
    final current = ref.mounted ? state.value : null;
    if (current != null) {
      state = AsyncData(change(current));
    }
  }
}
