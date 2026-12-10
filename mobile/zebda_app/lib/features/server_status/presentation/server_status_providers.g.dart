// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'server_status_providers.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning

@ProviderFor(serverStatusRepository)
final serverStatusRepositoryProvider = ServerStatusRepositoryProvider._();

final class ServerStatusRepositoryProvider
    extends
        $FunctionalProvider<
          ServerStatusRepository,
          ServerStatusRepository,
          ServerStatusRepository
        >
    with $Provider<ServerStatusRepository> {
  ServerStatusRepositoryProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'serverStatusRepositoryProvider',
        isAutoDispose: true,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$serverStatusRepositoryHash();

  @$internal
  @override
  $ProviderElement<ServerStatusRepository> $createElement(
    $ProviderPointer pointer,
  ) => $ProviderElement(pointer);

  @override
  ServerStatusRepository create(Ref ref) {
    return serverStatusRepository(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(ServerStatusRepository value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<ServerStatusRepository>(value),
    );
  }
}

String _$serverStatusRepositoryHash() =>
    r'2bb8086db3540cbfe47f4d495e52ddb38783bd4a';

@ProviderFor(serverStatus)
final serverStatusProvider = ServerStatusProvider._();

final class ServerStatusProvider
    extends
        $FunctionalProvider<
          AsyncValue<ServerStatus>,
          ServerStatus,
          FutureOr<ServerStatus>
        >
    with $FutureModifier<ServerStatus>, $FutureProvider<ServerStatus> {
  ServerStatusProvider._()
    : super(
        from: null,
        argument: null,
        retry: _noRetry,
        name: r'serverStatusProvider',
        isAutoDispose: true,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$serverStatusHash();

  @$internal
  @override
  $FutureProviderElement<ServerStatus> $createElement(
    $ProviderPointer pointer,
  ) => $FutureProviderElement(pointer);

  @override
  FutureOr<ServerStatus> create(Ref ref) {
    return serverStatus(ref);
  }
}

String _$serverStatusHash() => r'dae5e7184f4ed8698190a0a394673ce29d0a5736';
