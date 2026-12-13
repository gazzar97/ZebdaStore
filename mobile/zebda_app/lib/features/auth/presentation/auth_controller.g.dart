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

@ProviderFor(AuthController)
final authControllerProvider = AuthControllerProvider._();

/// The customer session (drives the router through `authRedirect`).
///
/// Starts as [AuthUnknown]; the splash screen (M01) calls [bootstrap].
/// Never decides profile completeness itself: it mirrors the API.
final class AuthControllerProvider
    extends $NotifierProvider<AuthController, AuthState> {
  /// The customer session (drives the router through `authRedirect`).
  ///
  /// Starts as [AuthUnknown]; the splash screen (M01) calls [bootstrap].
  /// Never decides profile completeness itself: it mirrors the API.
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

String _$authControllerHash() => r'98839b7d0e4fa6b7613530f8db329fa26f40e4d5';

/// The customer session (drives the router through `authRedirect`).
///
/// Starts as [AuthUnknown]; the splash screen (M01) calls [bootstrap].
/// Never decides profile completeness itself: it mirrors the API.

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
