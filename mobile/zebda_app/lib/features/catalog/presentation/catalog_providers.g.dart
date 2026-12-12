// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'catalog_providers.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning

@ProviderFor(catalogRepository)
final catalogRepositoryProvider = CatalogRepositoryProvider._();

final class CatalogRepositoryProvider
    extends
        $FunctionalProvider<
          CatalogRepository,
          CatalogRepository,
          CatalogRepository
        >
    with $Provider<CatalogRepository> {
  CatalogRepositoryProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'catalogRepositoryProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$catalogRepositoryHash();

  @$internal
  @override
  $ProviderElement<CatalogRepository> $createElement(
    $ProviderPointer pointer,
  ) => $ProviderElement(pointer);

  @override
  CatalogRepository create(Ref ref) {
    return catalogRepository(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(CatalogRepository value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<CatalogRepository>(value),
    );
  }
}

String _$catalogRepositoryHash() => r'e3d143a2f5cb3451cb804169dbfc28f15d4963a7';

@ProviderFor(searchHistory)
final searchHistoryProvider = SearchHistoryProvider._();

final class SearchHistoryProvider
    extends $FunctionalProvider<SearchHistory, SearchHistory, SearchHistory>
    with $Provider<SearchHistory> {
  SearchHistoryProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'searchHistoryProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$searchHistoryHash();

  @$internal
  @override
  $ProviderElement<SearchHistory> $createElement($ProviderPointer pointer) =>
      $ProviderElement(pointer);

  @override
  SearchHistory create(Ref ref) {
    return searchHistory(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(SearchHistory value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<SearchHistory>(value),
    );
  }
}

String _$searchHistoryHash() => r'89765a0b4b61632be5cd7fef02ac190b3dcaa7aa';

/// `GET /categories`, cached for the session (categories tab, listing
/// titles and sub-category chips). Retry = `ref.invalidate`.

@ProviderFor(categories)
final categoriesProvider = CategoriesProvider._();

/// `GET /categories`, cached for the session (categories tab, listing
/// titles and sub-category chips). Retry = `ref.invalidate`.

final class CategoriesProvider
    extends
        $FunctionalProvider<
          AsyncValue<List<Category>>,
          List<Category>,
          FutureOr<List<Category>>
        >
    with $FutureModifier<List<Category>>, $FutureProvider<List<Category>> {
  /// `GET /categories`, cached for the session (categories tab, listing
  /// titles and sub-category chips). Retry = `ref.invalidate`.
  CategoriesProvider._()
    : super(
        from: null,
        argument: null,
        retry: noRetry,
        name: r'categoriesProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$categoriesHash();

  @$internal
  @override
  $FutureProviderElement<List<Category>> $createElement(
    $ProviderPointer pointer,
  ) => $FutureProviderElement(pointer);

  @override
  FutureOr<List<Category>> create(Ref ref) {
    return categories(ref);
  }
}

String _$categoriesHash() => r'e691c2e7849cf1f64089796aaefcd4cde9eeb556';

/// Recent searches on the device (M07), newest first.

@ProviderFor(SearchHistoryController)
final searchHistoryControllerProvider = SearchHistoryControllerProvider._();

/// Recent searches on the device (M07), newest first.
final class SearchHistoryControllerProvider
    extends $AsyncNotifierProvider<SearchHistoryController, List<String>> {
  /// Recent searches on the device (M07), newest first.
  SearchHistoryControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: noRetry,
        name: r'searchHistoryControllerProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$searchHistoryControllerHash();

  @$internal
  @override
  SearchHistoryController create() => SearchHistoryController();
}

String _$searchHistoryControllerHash() =>
    r'758f0563d818929d4e8f48cca0f0454506964536';

/// Recent searches on the device (M07), newest first.

abstract class _$SearchHistoryController extends $AsyncNotifier<List<String>> {
  FutureOr<List<String>> build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AsyncValue<List<String>>, List<String>>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<List<String>>, List<String>>,
              AsyncValue<List<String>>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}

/// Clears the recent searches whenever the session ends (logout, account
/// deletion, revoked session, or no session at start-up). Watched by the
/// app root so it lives as long as the app; `auth` never imports `catalog`.

@ProviderFor(searchHistorySessionGuard)
final searchHistorySessionGuardProvider = SearchHistorySessionGuardProvider._();

/// Clears the recent searches whenever the session ends (logout, account
/// deletion, revoked session, or no session at start-up). Watched by the
/// app root so it lives as long as the app; `auth` never imports `catalog`.

final class SearchHistorySessionGuardProvider
    extends $FunctionalProvider<void, void, void>
    with $Provider<void> {
  /// Clears the recent searches whenever the session ends (logout, account
  /// deletion, revoked session, or no session at start-up). Watched by the
  /// app root so it lives as long as the app; `auth` never imports `catalog`.
  SearchHistorySessionGuardProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'searchHistorySessionGuardProvider',
        isAutoDispose: false,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$searchHistorySessionGuardHash();

  @$internal
  @override
  $ProviderElement<void> $createElement($ProviderPointer pointer) =>
      $ProviderElement(pointer);

  @override
  void create(Ref ref) {
    return searchHistorySessionGuard(ref);
  }

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(void value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<void>(value),
    );
  }
}

String _$searchHistorySessionGuardHash() =>
    r'93e650a6ed74ed9d22f025deea2ce5be4c9b87ab';
