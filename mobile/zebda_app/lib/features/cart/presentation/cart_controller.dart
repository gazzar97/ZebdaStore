import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/api/api_client_provider.dart';
import '../../../core/state/no_retry.dart';
import '../../auth/domain/auth_state.dart';
import '../../auth/presentation/auth_controller.dart';
import '../data/api_cart_repository.dart';
import '../domain/cart.dart';

part 'cart_controller.g.dart';

@Riverpod(keepAlive: true)
CartRepository cartRepository(Ref ref) =>
    ApiCartRepository(ref.watch(apiClientProvider));

/// What the cart screens show: the last quote from the API and the promo
/// code entered in this session (memory only).
final class CartState {
  const CartState({required this.quote, this.promoCode, this.isBusy = false});

  /// No session: an empty cart (no request is made).
  static const signedOut = CartState(quote: CartQuote.none);

  final CartQuote quote;

  /// The code sent with every quote, or `null`.
  final String? promoCode;

  /// An action or reload is in flight: cart controls are disabled.
  final bool isBusy;

  /// Number of cart lines (the cart tab badge; not units).
  int get lineCount => quote.lines.length;

  CartState copyWith({bool? isBusy}) => CartState(
    quote: quote,
    promoCode: promoCode,
    isBusy: isBusy ?? this.isBusy,
  );
}

/// Outcome of a [CartController] action, for the screen's feedback.
final class CartAction {
  const CartAction._({required this.ran}) : failure = null;

  /// Another action was in flight (or there is no session): nothing ran.
  static const ignored = CartAction._(ran: false);
  static const succeeded = CartAction._(ran: true);

  const CartAction.failed(Object this.failure) : ran = true;

  final bool ran;

  /// The `ApiFailure` of the change or of the quote that followed it; the
  /// screen shows `failureMessage` (the Problem `title`) in a snackbar.
  final Object? failure;

  bool get isSuccess => ran && failure == null;
}

/// Cart owner: the customer when signed in with a complete profile (the
/// cart endpoints need one, 06 §2.4), else `null`.
String? _cartOwner(AuthState auth) =>
    auth is Authenticated && auth.profileComplete ? auth.customerId : null;

/// The personal cart (M08, M09, tab badge). Kept alive and listened to by
/// the app root: it loads `GET /cart` when a customer session starts
/// (splash/login) and resets to [CartState.signedOut] when it ends, so
/// `auth` never imports `cart`.
///
/// Actions are serialised: while one is in flight, any other call returns
/// [CartAction.ignored] (controls are disabled meanwhile). Every action ends
/// with one fresh quote that includes the current promo code. A failed
/// change still re-quotes (e.g. a 409 `cart.item_out_of_stock`); a failed
/// quote keeps the last quote on screen. No amount, availability or
/// eligibility is computed here.
@Riverpod(keepAlive: true, retry: noRetry)
class CartController extends _$CartController {
  String? _owner;
  String? _promoCode;
  bool _busy = false;

  /// Incremented by every (re)build: results of actions that started in an
  /// earlier session are dropped.
  int _epoch = 0;

  CartRepository get _repository => ref.read(cartRepositoryProvider);

  /// The current session's loaded state, or `null` while its first quote
  /// is loading or failed (Riverpod then still carries the previous
  /// session's value).
  CartState? get _loaded =>
      state.isLoading || state.hasError ? null : state.value;

  @override
  Future<CartState> build() async {
    final owner = ref.watch(authControllerProvider.select(_cartOwner));
    final repository = ref.watch(cartRepositoryProvider);
    _epoch++;
    _owner = owner;
    _promoCode = null;
    _busy = false;
    if (owner == null) {
      return CartState.signedOut;
    }
    return CartState(quote: await repository.getCart());
  }

  /// Re-quotes the cart (tab selected, pull-to-refresh, retry).
  Future<CartAction> load() => _run();

  /// M08 «add to cart»: sets the variant to quantity 1. When no quote is
  /// loaded yet, it is fetched first and a variant already in the cart is
  /// left unchanged.
  Future<CartAction> add(String variantId) {
    final loaded = _loaded;
    return _run(
      change: () async {
        final quote = loaded == null ? await _fetch(_promoCode) : null;
        if (quote?.lineFor(variantId) == null) {
          await _repository.setQuantity(variantId, 1);
        }
      },
    );
  }

  /// Sets the line quantity (stepper); the API checks increases only.
  Future<CartAction> setQuantity(String variantId, int quantity) =>
      _run(change: () => _repository.setQuantity(variantId, quantity));

  Future<CartAction> remove(String variantId) =>
      _run(change: () => _repository.remove(variantId));

  Future<CartAction> clear() => _run(change: _repository.clear);

  /// Re-quotes with [code] (trimmed); its outcome is the quote's
  /// `promoCode` (the quote never fails on a code). Blank → ignored.
  Future<CartAction> applyPromo(String code) {
    final text = code.trim();
    if (text.isEmpty) {
      return Future.value(CartAction.ignored);
    }
    return _run(promoCode: (text,));
  }

  /// Re-quotes without a code (`GET /cart`).
  Future<CartAction> removePromo() => _run(promoCode: (null,));

  Future<CartQuote> _fetch(String? promoCode) => promoCode == null
      ? _repository.getCart()
      : _repository.quote(promoCode: promoCode);

  bool _isCurrent(int epoch) => ref.mounted && epoch == _epoch;

  /// Runs [change] (if any), then one quote with the promo code, which is
  /// [promoCode] when given (kept only when that quote succeeds).
  Future<CartAction> _run({
    Future<void> Function()? change,
    (String?,)? promoCode,
  }) async {
    if (_busy || _owner == null || state.isLoading) {
      return CartAction.ignored;
    }
    final epoch = _epoch;
    final previous = _loaded;
    final code = promoCode == null ? _promoCode : promoCode.$1;
    _busy = true;
    state = previous == null
        ? const AsyncLoading()
        : AsyncData(previous.copyWith(isBusy: true));

    Object? failure;
    try {
      if (change != null) {
        try {
          await change();
        } on Object catch (error) {
          failure = error;
        }
        if (!_isCurrent(epoch)) {
          return CartAction.ignored;
        }
      }
      try {
        final quote = await _fetch(code);
        if (!_isCurrent(epoch)) {
          return CartAction.ignored;
        }
        // Defensive (P3 Part B suggestion 2): an answer without `promoCode`
        // for a code that was sent drops the code here too.
        final kept = quote.promoCode == null ? null : code;
        _promoCode = kept;
        state = AsyncData(CartState(quote: quote, promoCode: kept));
      } on Object catch (error, stack) {
        if (!_isCurrent(epoch)) {
          return CartAction.ignored;
        }
        failure ??= error;
        state = previous == null
            ? AsyncError(error, stack)
            : AsyncData(previous.copyWith(isBusy: false));
      }
    } finally {
      if (_isCurrent(epoch)) {
        _busy = false;
      }
    }
    return failure == null ? CartAction.succeeded : CartAction.failed(failure);
  }
}
