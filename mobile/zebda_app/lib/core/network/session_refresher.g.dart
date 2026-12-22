// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'session_refresher.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// The app's [SessionRefresher]. `core` does not know the implementation:
/// the composition root (`bootstrap.dart`, tests) overrides this provider
/// with the auth feature's `tokenRefresherProvider`.

@ProviderFor(sessionRefresher)
final sessionRefresherProvider = SessionRefresherProvider._();

/// The app's [SessionRefresher]. `core` does not know the implementation:
/// the composition root (`bootstrap.dart`, tests) overrides this provider
/// with the auth feature's `tokenRefresherProvider`.

final class SessionRefresherProvider
    extends
        $FunctionalProvider<
          SessionRefresher,
          SessionRefresher,
          SessionRefresher
        >
    with $Provider<SessionRefresher> {
  /// The app's [SessionRefresher]. `core` does not know the implementation:
  /// the composition root (`bootstrap.dart`, tests) overrides this provider
  /// with the auth feature's `tokenRefresherProvider`.
  SessionRefresherProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'sessionRefresherProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$sessionRefresherHash();

  @$internal
  @override
  $ProviderElement<SessionRefresher> $createElement($ProviderPointer pointer) =>
      $ProviderElement(pointer);

  @override
  SessionRefresher create(Ref ref) {
    return sessionRefresher(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(SessionRefresher value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<SessionRefresher>(value),
    );
  }
}

String _$sessionRefresherHash() => r'1adcb4600ff74273618c9d09aeabb0442459594a';

/// The app's [SessionEndReporter]. Like [sessionRefresherProvider], `core`
/// does not know the implementation: the composition root overrides it with
/// the auth feature's `tokenRefresherProvider`.

@ProviderFor(sessionEndReporter)
final sessionEndReporterProvider = SessionEndReporterProvider._();

/// The app's [SessionEndReporter]. Like [sessionRefresherProvider], `core`
/// does not know the implementation: the composition root overrides it with
/// the auth feature's `tokenRefresherProvider`.

final class SessionEndReporterProvider
    extends
        $FunctionalProvider<
          SessionEndReporter,
          SessionEndReporter,
          SessionEndReporter
        >
    with $Provider<SessionEndReporter> {
  /// The app's [SessionEndReporter]. Like [sessionRefresherProvider], `core`
  /// does not know the implementation: the composition root overrides it with
  /// the auth feature's `tokenRefresherProvider`.
  SessionEndReporterProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'sessionEndReporterProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$sessionEndReporterHash();

  @$internal
  @override
  $ProviderElement<SessionEndReporter> $createElement(
    $ProviderPointer pointer,
  ) => $ProviderElement(pointer);

  @override
  SessionEndReporter create(Ref ref) {
    return sessionEndReporter(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(SessionEndReporter value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<SessionEndReporter>(value),
    );
  }
}

String _$sessionEndReporterHash() =>
    r'f0de35f03197cec5d29bbbbdf8fd85881dec6bad';
