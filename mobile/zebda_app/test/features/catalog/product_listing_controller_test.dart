import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/catalog_providers.dart';
import 'package:zebda_app/features/catalog/presentation/product_listing_controller.dart';

import '../../support/catalog_fakes.dart';

void main() {
  late MockCatalogRepository catalog;
  late ProviderContainer container;
  const query = ProductQuery(categoryId: 'cat-1', sort: ProductSort.priceAsc);
  final provider = productListingControllerProvider(query);

  setUpAll(registerCatalogFallbacks);

  setUp(() {
    catalog = MockCatalogRepository();
    container = ProviderContainer(
      overrides: [catalogRepositoryProvider.overrideWithValue(catalog)],
    );
    addTearDown(container.dispose);
  });

  void stubPage(int page, Future<ProductPage> Function() answer) {
    when(() => catalog.listProducts(query, page: page, pageSize: 20))
        .thenAnswer((_) => answer());
  }

  Future<PagedProducts> load() async {
    final sub = container.listen(provider, (_, _) {});
    addTearDown(sub.close);
    return container.read(provider.future);
  }

  ProductListingController notifier() => container.read(provider.notifier);

  test('first page of 20 with the query; hasMore by totalCount', () async {
    stubPage(1, () async => testPage(testCards(20), totalCount: 45));

    final state = await load();

    expect(state.items, hasLength(20));
    expect(state.page, 1);
    expect(state.totalCount, 45);
    expect(state.hasMore, isTrue);
    verify(() => catalog.listProducts(query, page: 1, pageSize: 20)).called(1);
  });

  test('loadMore appends pages and stops at totalCount', () async {
    stubPage(1, () async => testPage(testCards(20), totalCount: 45));
    stubPage(
      2,
      () async => testPage(testCards(20, start: 21), page: 2, totalCount: 45),
    );
    stubPage(
      3,
      () async => testPage(testCards(5, start: 41), page: 3, totalCount: 45),
    );
    await load();

    await notifier().loadMore();
    expect(container.read(provider).value!.items, hasLength(40));
    await notifier().loadMore();
    final state = container.read(provider).value!;
    expect(state.items, hasLength(45));
    expect(state.items.last.id, 'p-45');
    expect(state.hasMore, isFalse);

    await notifier().loadMore();
    verifyNever(() => catalog.listProducts(query, page: 4, pageSize: 20));
  });

  test('concurrent loadMore calls fetch the next page exactly once', () async {
    final page2 = Completer<ProductPage>();
    stubPage(1, () async => testPage(testCards(20), totalCount: 40));
    stubPage(2, () => page2.future);
    await load();

    final first = notifier().loadMore();
    final second = notifier().loadMore();
    expect(container.read(provider).value!.isLoadingMore, isTrue);
    page2.complete(testPage(testCards(20, start: 21), page: 2, totalCount: 40));
    await Future.wait([first, second]);

    verify(() => catalog.listProducts(query, page: 2, pageSize: 20)).called(1);
    expect(container.read(provider).value!.items, hasLength(40));
  });

  test(
    'error on page 2 keeps page 1; loadMore waits for an explicit retry',
    () async {
      var fail = true;
      stubPage(1, () async => testPage(testCards(20), totalCount: 40));
      stubPage(2, () async {
        if (fail) {
          throw const NetworkFailure();
        }
        return testPage(testCards(20, start: 21), page: 2, totalCount: 40);
      });
      await load();

      await notifier().loadMore();
      var state = container.read(provider).value!;
      expect(state.items, hasLength(20));
      expect(state.loadMoreError, isA<NetworkFailure>());
      expect(state.isLoadingMore, isFalse);

      await notifier().loadMore();
      verify(() => catalog.listProducts(query, page: 2, pageSize: 20))
          .called(1);

      fail = false;
      await notifier().retryLoadMore();
      state = container.read(provider).value!;
      expect(state.items, hasLength(40));
      expect(state.loadMoreError, isNull);
    },
  );

  test('an empty page ends paging even if totalCount is higher', () async {
    stubPage(1, () async => testPage(testCards(20), totalCount: 50));
    stubPage(2, () async => testPage(const [], page: 2, totalCount: 50));
    await load();

    await notifier().loadMore();

    expect(container.read(provider).value!.hasMore, isFalse);
  });

  test('refresh reloads page 1; a loadMore from before is ignored', () async {
    final page2 = Completer<ProductPage>();
    var firstPages = 0;
    stubPage(1, () async {
      firstPages++;
      return testPage(testCards(20), totalCount: 40);
    });
    stubPage(2, () => page2.future);
    await load();

    final more = notifier().loadMore();
    await notifier().refresh();
    page2.complete(testPage(testCards(20, start: 21), page: 2, totalCount: 40));
    await more;

    expect(firstPages, 2);
    final state = container.read(provider).value!;
    expect(state.items, hasLength(20));
    expect(state.page, 1);
  });

  test('retryLoadMore during a refresh does nothing (P3 AC 9)', () async {
    final refreshed = Completer<ProductPage>();
    var firstPages = 0;
    var failPage2 = true;
    var secondPages = 0;
    stubPage(1, () {
      firstPages++;
      return firstPages == 1
          ? Future.value(testPage(testCards(20), totalCount: 40))
          : refreshed.future;
    });
    stubPage(2, () async {
      secondPages++;
      if (failPage2) {
        throw const NetworkFailure();
      }
      return testPage(testCards(20, start: 21), page: 2, totalCount: 40);
    });
    await load();
    await notifier().loadMore();
    expect(container.read(provider).value!.loadMoreError, isNotNull);
    expect(secondPages, 1);

    failPage2 = false;
    final refresh = notifier().refresh();
    expect(container.read(provider).isLoading, isTrue);
    await notifier().retryLoadMore();
    expect(secondPages, 1, reason: 'no page 2 request while refreshing');

    refreshed.complete(testPage(testCards(20), totalCount: 40));
    await refresh;
    final state = container.read(provider).value!;
    expect(state.items, hasLength(20));
    expect(state.page, 1);
    expect(state.loadMoreError, isNull);
  });

  test('first page error is the provider error (no automatic retry)', () async {
    var calls = 0;
    stubPage(1, () async {
      calls++;
      throw const ApiProblem(status: 400, code: 'x', title: 't');
    });

    await expectLater(load(), throwsA(isA<ApiProblem>()));
    await Future<void>.delayed(const Duration(milliseconds: 10));
    expect(calls, 1);
    await notifier().loadMore();
    await notifier().retryLoadMore();
    expect(calls, 1);
  });

  test('ProductQuery value semantics', () {
    expect(
      const ProductQuery(q: 'a', sort: ProductSort.relevance),
      const ProductQuery(q: 'a', sort: ProductSort.relevance),
    );
    expect(
      const ProductQuery(q: 'a').hashCode,
      const ProductQuery(q: 'a').hashCode,
    );
    expect(const ProductQuery(q: 'a'), isNot(const ProductQuery(q: 'b')));
    expect(
      const ProductQuery(
        categoryId: 'c',
        onSale: true,
      ).copyWith(sort: ProductSort.newest),
      const ProductQuery(
        categoryId: 'c',
        onSale: true,
        sort: ProductSort.newest,
      ),
    );
    expect(const ProductQuery(q: 'x').toString(), contains('q: x'));
  });
}
