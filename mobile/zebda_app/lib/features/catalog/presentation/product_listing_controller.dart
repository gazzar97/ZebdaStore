import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/state/no_retry.dart';
import '../domain/catalog.dart';
import 'catalog_providers.dart';

part 'product_listing_controller.g.dart';

/// Loaded pages of a product listing.
final class PagedProducts {
  const PagedProducts({
    required this.items,
    required this.page,
    required this.totalCount,
    this.isLoadingMore = false,
    this.loadMoreError,
  });

  final List<ProductCard> items;

  /// Last loaded page (1-based).
  final int page;

  /// As reported by the API for the last loaded page.
  final int totalCount;
  final bool isLoadingMore;

  /// Failure of the last `loadMore`; the loaded items stay.
  final Object? loadMoreError;

  bool get hasMore => items.length < totalCount;

  PagedProducts copyWith({
    List<ProductCard>? items,
    int? page,
    int? totalCount,
    bool? isLoadingMore,
    Object? loadMoreError,
  }) => PagedProducts(
    items: items ?? this.items,
    page: page ?? this.page,
    totalCount: totalCount ?? this.totalCount,
    isLoadingMore: isLoadingMore ?? this.isLoadingMore,
    loadMoreError: loadMoreError,
  );
}

/// M06 / M07 results for one [ProductQuery]: the first page, then
/// [loadMore] (page size [pageSize]) until every item is loaded.
///
/// Each query is its own provider instance, so a slow response for an old
/// query can never replace the results of a newer one.
@Riverpod(retry: noRetry)
class ProductListingController extends _$ProductListingController {
  static const pageSize = 20;

  /// Incremented by every (re)build: a `loadMore` that started before a
  /// refresh is ignored when it completes.
  int _generation = 0;

  @override
  Future<PagedProducts> build(ProductQuery query) async {
    _generation++;
    final first = await ref
        .watch(catalogRepositoryProvider)
        .listProducts(query, page: 1, pageSize: pageSize);
    return PagedProducts(
      items: first.items,
      page: 1,
      totalCount: first.totalCount,
    );
  }

  /// Loads the next page; no-op while a page is loading, after a failed
  /// page (use [retryLoadMore]) or when everything is loaded.
  Future<void> loadMore() async {
    final current = state.value;
    if (current == null ||
        state.isLoading ||
        current.isLoadingMore ||
        current.loadMoreError != null ||
        !current.hasMore) {
      return;
    }
    await _fetchNext(current);
  }

  /// Retries the page that failed; no-op while page 1 is (re)loading
  /// (e.g. during a refresh) or while a page is loading.
  Future<void> retryLoadMore() async {
    final current = state.value;
    if (current == null || state.isLoading || current.isLoadingMore) {
      return;
    }
    await _fetchNext(current);
  }

  /// Reloads from page 1 (pull-to-refresh); throws `ApiFailure` on failure.
  Future<void> refresh() async {
    ref.invalidateSelf();
    await future;
  }

  Future<void> _fetchNext(PagedProducts current) async {
    final generation = _generation;
    state = AsyncData(current.copyWith(isLoadingMore: true));
    try {
      final next = await ref
          .read(catalogRepositoryProvider)
          .listProducts(query, page: current.page + 1, pageSize: pageSize);
      if (!ref.mounted || generation != _generation) {
        return;
      }
      state = AsyncData(
        PagedProducts(
          items: List.unmodifiable([...current.items, ...next.items]),
          page: current.page + 1,
          // An empty page ends paging even if the total moved meanwhile.
          totalCount: next.items.isEmpty
              ? current.items.length
              : next.totalCount,
        ),
      );
    } on Object catch (error) {
      if (!ref.mounted || generation != _generation) {
        return;
      }
      state = AsyncData(
        current.copyWith(isLoadingMore: false, loadMoreError: error),
      );
    }
  }
}
