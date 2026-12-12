// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'product_search_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// M07 search input: starts a search [debounce] after the last keystroke
/// once the trimmed text has [minLength] characters. Results and paging
/// come from `productListingControllerProvider(state.query)`; each query
/// is its own provider instance, so an earlier, slower response can never
/// replace the results of a newer query.
///
/// (Named `ProductSearchController` because Material already has a
/// `SearchController`.)

@ProviderFor(ProductSearchController)
final productSearchControllerProvider = ProductSearchControllerProvider._();

/// M07 search input: starts a search [debounce] after the last keystroke
/// once the trimmed text has [minLength] characters. Results and paging
/// come from `productListingControllerProvider(state.query)`; each query
/// is its own provider instance, so an earlier, slower response can never
/// replace the results of a newer query.
///
/// (Named `ProductSearchController` because Material already has a
/// `SearchController`.)
final class ProductSearchControllerProvider
    extends $NotifierProvider<ProductSearchController, SearchState> {
  /// M07 search input: starts a search [debounce] after the last keystroke
  /// once the trimmed text has [minLength] characters. Results and paging
  /// come from `productListingControllerProvider(state.query)`; each query
  /// is its own provider instance, so an earlier, slower response can never
  /// replace the results of a newer query.
  ///
  /// (Named `ProductSearchController` because Material already has a
  /// `SearchController`.)
  ProductSearchControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: null,
        name: r'productSearchControllerProvider',
        isAutoDispose: true,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$productSearchControllerHash();

  @$internal
  @override
  ProductSearchController create() => ProductSearchController();

  /// {@macro riverpod.override_with_value}
  Override overrideWithValue(SearchState value) {
    return $ProviderOverride(
      origin: this,
      providerOverride: $SyncValueProvider<SearchState>(value),
    );
  }
}

String _$productSearchControllerHash() =>
    r'1ff0a757a4116934d252f544ed3a12e41f469447';

/// M07 search input: starts a search [debounce] after the last keystroke
/// once the trimmed text has [minLength] characters. Results and paging
/// come from `productListingControllerProvider(state.query)`; each query
/// is its own provider instance, so an earlier, slower response can never
/// replace the results of a newer query.
///
/// (Named `ProductSearchController` because Material already has a
/// `SearchController`.)

abstract class _$ProductSearchController extends $Notifier<SearchState> {
  SearchState build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<SearchState, SearchState>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<SearchState, SearchState>,
              SearchState,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
