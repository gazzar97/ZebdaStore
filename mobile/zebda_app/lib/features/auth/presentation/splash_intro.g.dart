// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'splash_intro.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// Whether the splash (M01) brand animation has built the mark once
/// (D-056). The router keeps the app on the splash until it has, so the
/// owner's mark is always seen on launch; reduced motion reports it at once.

@ProviderFor(SplashIntro)
final splashIntroProvider = SplashIntroProvider._();

/// Whether the splash (M01) brand animation has built the mark once
/// (D-056). The router keeps the app on the splash until it has, so the
/// owner's mark is always seen on launch; reduced motion reports it at once.
final class SplashIntroProvider extends $NotifierProvider<SplashIntro, bool> {
  /// Whether the splash (M01) brand animation has built the mark once
  /// (D-056). The router keeps the app on the splash until it has, so the
  /// owner's mark is always seen on launch; reduced motion reports it at once.
  SplashIntroProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'splashIntroProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$splashIntroHash();

  @$internal
  @override
  SplashIntro create() => SplashIntro();

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(bool value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<bool>(value),
    );
  }
}

String _$splashIntroHash() => r'1c8db742fa8b99a0c9ac6859fd9984451d108c2a';

/// Whether the splash (M01) brand animation has built the mark once
/// (D-056). The router keeps the app on the splash until it has, so the
/// owner's mark is always seen on launch; reduced motion reports it at once.

abstract class _$SplashIntro extends $Notifier<bool> {
  bool build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<bool, bool>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<bool, bool>,
              bool,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
