// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'cart_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning

@ProviderFor(cartRepository)
final cartRepositoryProvider = CartRepositoryProvider._();

final class CartRepositoryProvider
    extends $FunctionalProvider<CartRepository, CartRepository, CartRepository>
    with $Provider<CartRepository> {
  CartRepositoryProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'cartRepositoryProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$cartRepositoryHash();

  @$internal
  @override
  $ProviderElement<CartRepository> $createElement($ProviderPointer pointer) =>
      $ProviderElement(pointer);

  @override
  CartRepository create(Ref ref) {
    return cartRepository(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(CartRepository value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<CartRepository>(value),
    );
  }
}

String _$cartRepositoryHash() => r'f14e505d413b7518a63b6add26adc6805b6fdbc5';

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

@ProviderFor(CartController)
final cartControllerProvider = CartControllerProvider._();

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
final class CartControllerProvider
    extends $AsyncNotifierProvider<CartController, CartState> {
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
  CartControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: noRetry,
        name: r'cartControllerProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$cartControllerHash();

  @$internal
  @override
  CartController create() => CartController();
}

String _$cartControllerHash() => r'994181ee1d0715dc6709c12f071198d881d5eeb1';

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

abstract class _$CartController extends $AsyncNotifier<CartState> {
  FutureOr<CartState> build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AsyncValue<CartState>, CartState>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<CartState>, CartState>,
              AsyncValue<CartState>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
