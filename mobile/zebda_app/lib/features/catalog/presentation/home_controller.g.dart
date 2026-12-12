// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'home_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// `GET /home` for M05. Kept alive so switching tabs keeps the content.

@ProviderFor(HomeController)
final homeControllerProvider = HomeControllerProvider._();

/// `GET /home` for M05. Kept alive so switching tabs keeps the content.
final class HomeControllerProvider
    extends $AsyncNotifierProvider<HomeController, HomeContent> {
  /// `GET /home` for M05. Kept alive so switching tabs keeps the content.
  HomeControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: noRetry,
        name: r'homeControllerProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$homeControllerHash();

  @$internal
  @override
  HomeController create() => HomeController();
}

String _$homeControllerHash() => r'e0d7d2a6e01506a06a890489e1661b47742d97c9';

/// `GET /home` for M05. Kept alive so switching tabs keeps the content.

abstract class _$HomeController extends $AsyncNotifier<HomeContent> {
  FutureOr<HomeContent> build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AsyncValue<HomeContent>, HomeContent>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<HomeContent>, HomeContent>,
              AsyncValue<HomeContent>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
