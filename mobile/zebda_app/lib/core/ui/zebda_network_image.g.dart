// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'zebda_network_image.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// Disk-cached network images (`cached_network_image`, 04 §5). Tests
/// override it with an in-memory image (no network in tests).

@ProviderFor(networkImageProviderFactory)
final networkImageProviderFactoryProvider =
    NetworkImageProviderFactoryProvider._();

/// Disk-cached network images (`cached_network_image`, 04 §5). Tests
/// override it with an in-memory image (no network in tests).

final class NetworkImageProviderFactoryProvider
    extends
        $FunctionalProvider<
          NetworkImageProviderFactory,
          NetworkImageProviderFactory,
          NetworkImageProviderFactory
        >
    with $Provider<NetworkImageProviderFactory> {
  /// Disk-cached network images (`cached_network_image`, 04 §5). Tests
  /// override it with an in-memory image (no network in tests).
  NetworkImageProviderFactoryProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'networkImageProviderFactoryProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$networkImageProviderFactoryHash();

  @$internal
  @override
  $ProviderElement<NetworkImageProviderFactory> $createElement(
    $ProviderPointer pointer,
  ) => $ProviderElement(pointer);

  @override
  NetworkImageProviderFactory create(Ref ref) {
    return networkImageProviderFactory(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(NetworkImageProviderFactory value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<NetworkImageProviderFactory>(value),
    );
  }
}

String _$networkImageProviderFactoryHash() =>
    r'348fc881d5ca21a850ced18aef1bad370f6b8334';
