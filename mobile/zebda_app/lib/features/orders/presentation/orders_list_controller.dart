import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/state/no_retry.dart';
import '../domain/orders.dart';
import 'orders_providers.dart';

part 'orders_list_controller.g.dart';

/// Loaded pages of M17.
final class PagedOrders {
  const PagedOrders({
    required this.items,
    required this.page,
    required this.totalCount,
    this.isLoadingMore = false,
    this.loadMoreError,
  });

  final List<OrderSummary> items;

  /// Last loaded page (1-based).
  final int page;

  /// As reported by the API for the last loaded page.
  final int totalCount;
  final bool isLoadingMore;

  /// Failure of the last `loadMore`; the loaded items stay.
  final Object? loadMoreError;

  bool get hasMore => items.length < totalCount;

  PagedOrders copyWith({bool? isLoadingMore, Object? loadMoreError}) =>
      PagedOrders(
        items: items,
        page: page,
        totalCount: totalCount,
        isLoadingMore: isLoadingMore ?? this.isLoadingMore,
        loadMoreError: loadMoreError,
      );
}

/// M17: the customer's orders, newest first (API order), [pageSize] per
/// page. Auto-disposed, so every visit to M17 loads fresh (checkout relies
/// on this to show a just-placed order).
@Riverpod(retry: noRetry)
class OrdersListController extends _$OrdersListController {
  static const pageSize = 20;

  /// Incremented by every (re)build: a `loadMore` that started before a
  /// refresh is ignored when it completes.
  int _generation = 0;

  @override
  Future<PagedOrders> build() async {
    _generation++;
    final first = await ref
        .watch(ordersRepositoryProvider)
        .list(page: 1, pageSize: pageSize);
    return PagedOrders(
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

  Future<void> _fetchNext(PagedOrders current) async {
    final generation = _generation;
    state = AsyncData(current.copyWith(isLoadingMore: true));
    try {
      final next = await ref
          .read(ordersRepositoryProvider)
          .list(page: current.page + 1, pageSize: pageSize);
      if (!ref.mounted || generation != _generation) {
        return;
      }
      state = AsyncData(
        PagedOrders(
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
