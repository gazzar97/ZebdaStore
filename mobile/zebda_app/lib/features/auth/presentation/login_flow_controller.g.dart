// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'login_flow_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// Holds the current [LoginFlowState] (empty before M02 succeeds).
///
/// Every method throws `ApiFailure` to the calling screen, which shows the
/// server `title` and branches on `code`.

@ProviderFor(LoginFlowController)
final loginFlowControllerProvider = LoginFlowControllerProvider._();

/// Holds the current [LoginFlowState] (empty before M02 succeeds).
///
/// Every method throws `ApiFailure` to the calling screen, which shows the
/// server `title` and branches on `code`.
final class LoginFlowControllerProvider
    extends $NotifierProvider<LoginFlowController, LoginFlowState> {
  /// Holds the current [LoginFlowState] (empty before M02 succeeds).
  ///
  /// Every method throws `ApiFailure` to the calling screen, which shows the
  /// server `title` and branches on `code`.
  LoginFlowControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'loginFlowControllerProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$loginFlowControllerHash();

  @$internal
  @override
  LoginFlowController create() => LoginFlowController();

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(LoginFlowState value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<LoginFlowState>(value),
    );
  }
}

String _$loginFlowControllerHash() =>
    r'f7d9582a98983140b8047d5b50dcbe81aa33426d';

/// Holds the current [LoginFlowState] (empty before M02 succeeds).
///
/// Every method throws `ApiFailure` to the calling screen, which shows the
/// server `title` and branches on `code`.

abstract class _$LoginFlowController extends $Notifier<LoginFlowState> {
  LoginFlowState build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<LoginFlowState, LoginFlowState>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<LoginFlowState, LoginFlowState>,
              LoginFlowState,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
