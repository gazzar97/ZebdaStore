// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'auth_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// The customer session (drives the router through `authRedirect`).
///
/// Starts as [AuthUnknown]; the splash screen (M01) calls [bootstrap].
/// Never decides profile completeness itself: it mirrors the API.
///
/// Every session end also deletes the push token, best effort
/// ([PushMessaging.deleteToken]; 07 "P4 scope", push).

@ProviderFor(AuthController)
final authControllerProvider = AuthControllerProvider._();

/// The customer session (drives the router through `authRedirect`).
///
/// Starts as [AuthUnknown]; the splash screen (M01) calls [bootstrap].
/// Never decides profile completeness itself: it mirrors the API.
///
/// Every session end also deletes the push token, best effort
/// ([PushMessaging.deleteToken]; 07 "P4 scope", push).
final class AuthControllerProvider
    extends $NotifierProvider<AuthController, AuthState> {
  /// The customer session (drives the router through `authRedirect`).
  ///
  /// Starts as [AuthUnknown]; the splash screen (M01) calls [bootstrap].
  /// Never decides profile completeness itself: it mirrors the API.
  ///
  /// Every session end also deletes the push token, best effort
  /// ([PushMessaging.deleteToken]; 07 "P4 scope", push).
  AuthControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'authControllerProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$authControllerHash();

  @$internal
  @override
  AuthController create() => AuthController();

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(AuthState value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<AuthState>(value),
    );
  }
}

String _$authControllerHash() => r'50f3f0a62b441d1fa3871b41034243f3777ac0c1';

/// The customer session (drives the router through `authRedirect`).
///
/// Starts as [AuthUnknown]; the splash screen (M01) calls [bootstrap].
/// Never decides profile completeness itself: it mirrors the API.
///
/// Every session end also deletes the push token, best effort
/// ([PushMessaging.deleteToken]; 07 "P4 scope", push).

abstract class _$AuthController extends $Notifier<AuthState> {
  AuthState build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AuthState, AuthState>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AuthState, AuthState>,
              AuthState,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
