// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'app_platform.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning

@ProviderFor(appPlatform)
final appPlatformProvider = AppPlatformProvider._();

final class AppPlatformProvider
    extends $FunctionalProvider<AppPlatform, AppPlatform, AppPlatform>
    with $Provider<AppPlatform> {
  AppPlatformProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'appPlatformProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$appPlatformHash();

  @$internal
  @override
  $ProviderElement<AppPlatform> $createElement($ProviderPointer pointer) =>
      $ProviderElement(pointer);

  @override
  AppPlatform create(Ref ref) {
    return appPlatform(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(AppPlatform value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<AppPlatform>(value),
    );
  }
}

String _$appPlatformHash() => r'dff84ff8d0d20bd01abe565b94454c935569f8b4';
