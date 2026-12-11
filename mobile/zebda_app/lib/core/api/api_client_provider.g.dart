// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'api_client_provider.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// Generated API client (swagger_parser) over the app's configured [Dio].

@ProviderFor(apiClient)
final apiClientProvider = ApiClientProvider._();

/// Generated API client (swagger_parser) over the app's configured [Dio].

final class ApiClientProvider
    extends $FunctionalProvider<ZebdaApiClient, ZebdaApiClient, ZebdaApiClient>
    with $Provider<ZebdaApiClient> {
  /// Generated API client (swagger_parser) over the app's configured [Dio].
  ApiClientProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'apiClientProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$apiClientHash();

  @$internal
  @override
  $ProviderElement<ZebdaApiClient> $createElement($ProviderPointer pointer) =>
      $ProviderElement(pointer);

  @override
  ZebdaApiClient create(Ref ref) {
    return apiClient(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(ZebdaApiClient value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<ZebdaApiClient>(value),
    );
  }
}

String _$apiClientHash() => r'60169bd6bc09f036762b280ba8cd5c11176a7bdc';
