// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'login_flow_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// Holds the current [LoginChallenge] (`null` before M02 succeeds).
///
/// Every method throws `ApiFailure` to the calling screen, which shows the
/// server `title` and branches on `code`.

@ProviderFor(LoginFlowController)
final loginFlowControllerProvider = LoginFlowControllerProvider._();

/// Holds the current [LoginChallenge] (`null` before M02 succeeds).
///
/// Every method throws `ApiFailure` to the calling screen, which shows the
/// server `title` and branches on `code`.
final class LoginFlowControllerProvider
    extends $NotifierProvider<LoginFlowController, LoginChallenge?> {
  /// Holds the current [LoginChallenge] (`null` before M02 succeeds).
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
  Override overrideWithValue(LoginChallenge? value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<LoginChallenge?>(value),
    );
  }
}

String _$loginFlowControllerHash() =>
    r'a2afcaadfcffaafc223fb1cebef7fa9c8d703118';

/// Holds the current [LoginChallenge] (`null` before M02 succeeds).
///
/// Every method throws `ApiFailure` to the calling screen, which shows the
/// server `title` and branches on `code`.

abstract class _$LoginFlowController extends $Notifier<LoginChallenge?> {
  LoginChallenge? build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<LoginChallenge?, LoginChallenge?>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<LoginChallenge?, LoginChallenge?>,
              LoginChallenge?,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
