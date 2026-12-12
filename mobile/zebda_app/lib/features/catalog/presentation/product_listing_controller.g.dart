// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'product_listing_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// M06 / M07 results for one [ProductQuery]: the first page, then
/// [loadMore] (page size [pageSize]) until every item is loaded.
///
/// Each query is its own provider instance, so a slow response for an old
/// query can never replace the results of a newer one.

@ProviderFor(ProductListingController)
final productListingControllerProvider = ProductListingControllerFamily._();

/// M06 / M07 results for one [ProductQuery]: the first page, then
/// [loadMore] (page size [pageSize]) until every item is loaded.
///
/// Each query is its own provider instance, so a slow response for an old
/// query can never replace the results of a newer one.
final class ProductListingControllerProvider
    extends $AsyncNotifierProvider<ProductListingController, PagedProducts> {
  /// M06 / M07 results for one [ProductQuery]: the first page, then
  /// [loadMore] (page size [pageSize]) until every item is loaded.
  ///
  /// Each query is its own provider instance, so a slow response for an old
  /// query can never replace the results of a newer one.
  ProductListingControllerProvider._({
    required ProductListingControllerFamily super.from,
    required ProductQuery super.argument,
  }) : super(
         retry: noRetry,
         name: r'productListingControllerProvider',
         isAutoDispose: true,
         dependencies: null,
         $allTransitiveDependencies: null,
       );

  @override
  String debugGetCreateSourceHash() => _$productListingControllerHash();

  @override
  String toString() {
    return r'productListingControllerProvider'
        ''
        '($argument)';
  }

  @$internal
  @override
  ProductListingController create() => ProductListingController();

  @override
  bool operator ==(Object other) {
    return other is ProductListingControllerProvider &&
        other.argument == argument;
  }

  @override
  int get hashCode {
    return argument.hashCode;
  }
}

String _$productListingControllerHash() =>
    r'3aa1c6b9cf65766b55078f21a3eaf7e939e65cf2';

/// M06 / M07 results for one [ProductQuery]: the first page, then
/// [loadMore] (page size [pageSize]) until every item is loaded.
///
/// Each query is its own provider instance, so a slow response for an old
/// query can never replace the results of a newer one.

final class ProductListingControllerFamily extends $Family
    with
        $ClassFamilyOverride<
          ProductListingController,
          AsyncValue<PagedProducts>,
          PagedProducts,
          FutureOr<PagedProducts>,
          ProductQuery
        > {
  ProductListingControllerFamily._()
    : super(
        retry: noRetry,
        name: r'productListingControllerProvider',
        dependencies: null,
        $allTransitiveDependencies: null,
        isAutoDispose: true,
      );

  /// M06 / M07 results for one [ProductQuery]: the first page, then
  /// [loadMore] (page size [pageSize]) until every item is loaded.
  ///
  /// Each query is its own provider instance, so a slow response for an old
  /// query can never replace the results of a newer one.

  ProductListingControllerProvider call(ProductQuery query) =>
      ProductListingControllerProvider._(argument: query, from: this);

  @override
  String toString() => r'productListingControllerProvider';
}

/// M06 / M07 results for one [ProductQuery]: the first page, then
/// [loadMore] (page size [pageSize]) until every item is loaded.
///
/// Each query is its own provider instance, so a slow response for an old
/// query can never replace the results of a newer one.

abstract class _$ProductListingController
    extends $AsyncNotifier<PagedProducts> {
  late final _$args = ref.$arg as ProductQuery;
  ProductQuery get query => _$args;

  FutureOr<PagedProducts> build(ProductQuery query);
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AsyncValue<PagedProducts>, PagedProducts>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<PagedProducts>, PagedProducts>,
              AsyncValue<PagedProducts>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, () => build(_$args));
  }
}
