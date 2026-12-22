// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'app_resume_refresh.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// Refreshes the notifications inbox when the app comes back to the
/// foreground with a customer signed in (07 "P4 scope", M21 and the bell).
/// Watched by the app root, so it lives with the app.

@ProviderFor(appResumeRefresh)
final appResumeRefreshProvider = AppResumeRefreshProvider._();

/// Refreshes the notifications inbox when the app comes back to the
/// foreground with a customer signed in (07 "P4 scope", M21 and the bell).
/// Watched by the app root, so it lives with the app.

final class AppResumeRefreshProvider
    extends
        $FunctionalProvider<
          AppLifecycleListener,
          AppLifecycleListener,
          AppLifecycleListener
        >
    with $Provider<AppLifecycleListener> {
  /// Refreshes the notifications inbox when the app comes back to the
  /// foreground with a customer signed in (07 "P4 scope", M21 and the bell).
  /// Watched by the app root, so it lives with the app.
  AppResumeRefreshProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'appResumeRefreshProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$appResumeRefreshHash();

  @$internal
  @override
  $ProviderElement<AppLifecycleListener> $createElement(
    $ProviderPointer pointer,
  ) => $ProviderElement(pointer);

  @override
  AppLifecycleListener create(Ref ref) {
    return appResumeRefresh(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(AppLifecycleListener value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<AppLifecycleListener>(value),
    );
  }
}

String _$appResumeRefreshHash() => r'222dd9a285faaf921cebce9376c79f5eb8da08ba';
