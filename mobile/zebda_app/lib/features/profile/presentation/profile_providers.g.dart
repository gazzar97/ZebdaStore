// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'profile_providers.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// `GET /me` for the account screen; `save` replaces it with the API answer.

@ProviderFor(MeController)
final meControllerProvider = MeControllerProvider._();

/// `GET /me` for the account screen; `save` replaces it with the API answer.
final class MeControllerProvider
    extends $AsyncNotifierProvider<MeController, Me> {
  /// `GET /me` for the account screen; `save` replaces it with the API answer.
  MeControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: _noRetry,
        name: r'meControllerProvider',
        isAutoDispose: true,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$meControllerHash();

  @$internal
  @override
  MeController create() => MeController();
}

String _$meControllerHash() => r'49f65e014feb93de7fdf1fc439a431feb876e70f';

/// `GET /me` for the account screen; `save` replaces it with the API answer.

abstract class _$MeController extends $AsyncNotifier<Me> {
  FutureOr<Me> build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AsyncValue<Me>, Me>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<Me>, Me>,
              AsyncValue<Me>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}

/// `GET /me/addresses`. Every change re-fetches the list from the API; the
/// app never decides which address is the default.

@ProviderFor(AddressesController)
final addressesControllerProvider = AddressesControllerProvider._();

/// `GET /me/addresses`. Every change re-fetches the list from the API; the
/// app never decides which address is the default.
final class AddressesControllerProvider
    extends $AsyncNotifierProvider<AddressesController, List<Address>> {
  /// `GET /me/addresses`. Every change re-fetches the list from the API; the
  /// app never decides which address is the default.
  AddressesControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: _noRetry,
        name: r'addressesControllerProvider',
        isAutoDispose: true,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$addressesControllerHash();

  @$internal
  @override
  AddressesController create() => AddressesController();
}

String _$addressesControllerHash() =>
    r'208d33f3b3ddabd07127f191954ad54555299bcb';

/// `GET /me/addresses`. Every change re-fetches the list from the API; the
/// app never decides which address is the default.

abstract class _$AddressesController extends $AsyncNotifier<List<Address>> {
  FutureOr<List<Address>> build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AsyncValue<List<Address>>, List<Address>>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<List<Address>>, List<Address>>,
              AsyncValue<List<Address>>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
