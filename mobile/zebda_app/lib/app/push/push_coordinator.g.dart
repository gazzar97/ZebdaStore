// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'push_coordinator.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// Push behaviour of the app (P4 design note 7, 07 "P4 scope", D9), over
/// the [PushMessaging] port. Started by `ZebdaApp` and kept alive.

@ProviderFor(pushCoordinator)
final pushCoordinatorProvider = PushCoordinatorProvider._();

/// Push behaviour of the app (P4 design note 7, 07 "P4 scope", D9), over
/// the [PushMessaging] port. Started by `ZebdaApp` and kept alive.

final class PushCoordinatorProvider
    extends
        $FunctionalProvider<PushCoordinator, PushCoordinator, PushCoordinator>
    with $Provider<PushCoordinator> {
  /// Push behaviour of the app (P4 design note 7, 07 "P4 scope", D9), over
  /// the [PushMessaging] port. Started by `ZebdaApp` and kept alive.
  PushCoordinatorProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'pushCoordinatorProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$pushCoordinatorHash();

  @$internal
  @override
  $ProviderElement<PushCoordinator> $createElement($ProviderPointer pointer) =>
      $ProviderElement(pointer);

  @override
  PushCoordinator create(Ref ref) {
    return pushCoordinator(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(PushCoordinator value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<PushCoordinator>(value),
    );
  }
}

String _$pushCoordinatorHash() => r'bebe6a0b0b40abbee767a3fcaba37a9cc308f7fa';
