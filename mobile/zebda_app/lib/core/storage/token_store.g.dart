// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'token_store.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// flutter_secure_storage v11 removed `encryptedSharedPreferences`; its
/// recommended Android default (keystore-backed AES-GCM) is used as-is.

@ProviderFor(tokenStore)
final tokenStoreProvider = TokenStoreProvider._();

/// flutter_secure_storage v11 removed `encryptedSharedPreferences`; its
/// recommended Android default (keystore-backed AES-GCM) is used as-is.

final class TokenStoreProvider
    extends $FunctionalProvider<TokenStore, TokenStore, TokenStore>
    with $Provider<TokenStore> {
  /// flutter_secure_storage v11 removed `encryptedSharedPreferences`; its
  /// recommended Android default (keystore-backed AES-GCM) is used as-is.
  TokenStoreProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'tokenStoreProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$tokenStoreHash();

  @$internal
  @override
  $ProviderElement<TokenStore> $createElement($ProviderPointer pointer) =>
      $ProviderElement(pointer);

  @override
  TokenStore create(Ref ref) {
    return tokenStore(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(TokenStore value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<TokenStore>(value),
    );
  }
}

String _$tokenStoreHash() => r'3364e3427aa933e801e17d1d1e36212ec53240c7';
