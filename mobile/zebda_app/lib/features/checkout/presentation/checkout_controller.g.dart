// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'checkout_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning

@ProviderFor(checkoutRepository)
final checkoutRepositoryProvider = CheckoutRepositoryProvider._();

final class CheckoutRepositoryProvider
    extends
        $FunctionalProvider<
          CheckoutRepository,
          CheckoutRepository,
          CheckoutRepository
        >
    with $Provider<CheckoutRepository> {
  CheckoutRepositoryProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'checkoutRepositoryProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$checkoutRepositoryHash();

  @$internal
  @override
  $ProviderElement<CheckoutRepository> $createElement(
    $ProviderPointer pointer,
  ) => $ProviderElement(pointer);

  @override
  CheckoutRepository create(Ref ref) {
    return checkoutRepository(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(CheckoutRepository value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<CheckoutRepository>(value),
    );
  }
}

String _$checkoutRepositoryHash() =>
    r'466237d153e55ef507c8273a1286b24b7ff33a87';

/// New `Idempotency-Key` values (UUID v4); replaced in tests.

@ProviderFor(idempotencyKeyFactory)
final idempotencyKeyFactoryProvider = IdempotencyKeyFactoryProvider._();

/// New `Idempotency-Key` values (UUID v4); replaced in tests.

final class IdempotencyKeyFactoryProvider
    extends
        $FunctionalProvider<
          String Function(),
          String Function(),
          String Function()
        >
    with $Provider<String Function()> {
  /// New `Idempotency-Key` values (UUID v4); replaced in tests.
  IdempotencyKeyFactoryProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'idempotencyKeyFactoryProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$idempotencyKeyFactoryHash();

  @$internal
  @override
  $ProviderElement<String Function()> $createElement(
    $ProviderPointer pointer,
  ) => $ProviderElement(pointer);

  @override
  String Function() create(Ref ref) {
    return idempotencyKeyFactory(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(String Function() value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<String Function()>(value),
    );
  }
}

String _$idempotencyKeyFactoryHash() =>
    r'87f960a0ff3dd74a08a8fba4eac3318c8a522df6';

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

@ProviderFor(CheckoutController)
final checkoutControllerProvider = CheckoutControllerProvider._();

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
final class CheckoutControllerProvider
    extends $AsyncNotifierProvider<CheckoutController, CheckoutState> {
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
  CheckoutControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: noRetry,
        name: r'checkoutControllerProvider',
        isAutoDispose: true,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$checkoutControllerHash();

  @$internal
  @override
  CheckoutController create() => CheckoutController();
}

String _$checkoutControllerHash() =>
    r'ee00570ed672a39344328714f69a426f384b843c';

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

abstract class _$CheckoutController extends $AsyncNotifier<CheckoutState> {
  FutureOr<CheckoutState> build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AsyncValue<CheckoutState>, CheckoutState>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<CheckoutState>, CheckoutState>,
              AsyncValue<CheckoutState>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
