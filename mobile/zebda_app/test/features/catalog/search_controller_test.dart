import 'dart:async';

import 'package:fake_async/fake_async.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/catalog/domain/catalog.dart';
import 'package:zebda_app/features/catalog/presentation/catalog_providers.dart';
import 'package:zebda_app/features/catalog/presentation/product_listing_controller.dart';
import 'package:zebda_app/features/catalog/presentation/product_search_controller.dart';

import '../../support/catalog_fakes.dart';
import '../../support/container.dart';
import '../../support/fakes.dart';
import '../../support/mocks.dart';

/// P2 AC 8.
void main() {
  late MockCatalogRepository catalog;
  late InMemorySearchHistory history;

  setUpAll(() {
    registerFallbacks();
    registerCatalogFallbacks();
  });

  setUp(() {
    catalog = MockCatalogRepository();
    history = InMemorySearchHistory();
    when(
      () => catalog.listProducts(
        any(),
        page: any(named: 'page'),
        pageSize: any(named: 'pageSize'),
      ),
    ).thenAnswer((_) async => testPage(testCards(1)));
  });

  ProviderContainer catalogContainer() {
    final container = ProviderContainer(
      overrides: [
        catalogRepositoryProvider.overrideWithValue(catalog),
        searchHistoryProvider.overrideWithValue(history),
      ],
    );
    addTearDown(container.dispose);
    return container;
  }

  List<String?> searchedQueries() => verify(
    () => catalog.listProducts(
      captureAny(),
      page: any(named: 'page'),
      pageSize: any(named: 'pageSize'),
    ),
  ).captured.map((q) => (q as ProductQuery).q).toList();

  /// Listens to the controller and to the results of its current query,
  /// as `SearchScreen` does.
  void listenLikeTheScreen(ProviderContainer container) {
    ProviderSubscription<Object?>? results;
    final search = container.listen(productSearchControllerProvider, (_, next) {
      final query = next.query;
      results?.close();
      results = query == null
          ? null
          : container.listen(
              productListingControllerProvider(query),
              (_, _) {},
            );
    }, fireImmediately: true);
    addTearDown(() {
      results?.close();
      search.close();
    });
  }

  ProductSearchController controller(ProviderContainer c) =>
      c.read(productSearchControllerProvider.notifier);

  test('one character sends nothing; two characters search after 300 ms '
      'with sort Relevance', () {
    fakeAsync((async) {
      final container = catalogContainer();
      listenLikeTheScreen(container);

      controller(container).textChanged('ج');
      async.elapse(const Duration(seconds: 1));
      verifyNever(
        () => catalog.listProducts(
          any(),
          page: any(named: 'page'),
          pageSize: any(named: 'pageSize'),
        ),
      );
      expect(container.read(productSearchControllerProvider).query, isNull);

      controller(container).textChanged('جبن');
      async.elapse(const Duration(milliseconds: 299));
      expect(container.read(productSearchControllerProvider).query, isNull);
      async.elapse(const Duration(milliseconds: 1));
      async.flushMicrotasks();

      expect(
        container.read(productSearchControllerProvider).query,
        const ProductQuery(q: 'جبن', sort: ProductSort.relevance),
      );
      expect(searchedQueries(), ['جبن']);
    });
  });

  test('typing quickly sends only the last query', () {
    fakeAsync((async) {
      final container = catalogContainer();
      listenLikeTheScreen(container);

      for (final text in ['جب', 'جبن', 'جبنة', 'جبنة ب']) {
        controller(container).textChanged(text);
        async.elapse(const Duration(milliseconds: 100));
      }
      async.elapse(const Duration(milliseconds: 300));
      async.flushMicrotasks();

      expect(searchedQueries(), ['جبنة ب']);
    });
  });

  test('a slower earlier response never replaces a newer one', () async {
    final slow = Completer<ProductPage>();
    final fast = Completer<ProductPage>();
    when(
      () => catalog.listProducts(
        const ProductQuery(q: 'جبن', sort: ProductSort.relevance),
        page: 1,
        pageSize: 20,
      ),
    ).thenAnswer((_) => slow.future);
    when(
      () => catalog.listProducts(
        const ProductQuery(q: 'شاي', sort: ProductSort.relevance),
        page: 1,
        pageSize: 20,
      ),
    ).thenAnswer((_) => fast.future);
    final container = catalogContainer();
    listenLikeTheScreen(container);

    controller(container).submit('جبن');
    await Future<void>.delayed(Duration.zero);
    controller(container).submit('شاي');
    await Future<void>.delayed(Duration.zero);
    fast.complete(testPage([testCard(id: 'tea', name: 'شاي')]));
    await Future<void>.delayed(Duration.zero);
    slow.complete(testPage([testCard(id: 'cheese', name: 'جبنة')]));
    await Future<void>.delayed(Duration.zero);

    final query = container.read(productSearchControllerProvider).query!;
    expect(query.q, 'شاي');
    final shown = container.read(productListingControllerProvider(query));
    expect(shown.value!.items.single.id, 'tea');
  });

  test('submit searches now and returns the trimmed text; short is null', () {
    fakeAsync((async) {
      final container = catalogContainer();
      listenLikeTheScreen(container);

      expect(controller(container).submit(' ج '), isNull);
      expect(controller(container).submit('  جبنه  '), 'جبنه');
      async.flushMicrotasks();
      expect(searchedQueries(), ['جبنه']);

      controller(container).textChanged('');
      expect(container.read(productSearchControllerProvider).query, isNull);
      expect(container.read(productSearchControllerProvider).text, '');
    });
  });

  test('a pending debounce is cancelled by a shorter text', () {
    fakeAsync((async) {
      final container = catalogContainer();
      listenLikeTheScreen(container);

      controller(container).textChanged('جبن');
      async.elapse(const Duration(milliseconds: 100));
      controller(container).textChanged('ج');
      async.elapse(const Duration(seconds: 1));

      expect(container.read(productSearchControllerProvider).query, isNull);
    });
  });

  test('q is capped at 100 UTF-16 code units (06 §2.3)', () {
    final container = catalogContainer();
    final long = 'ب' * 101;

    expect(controller(container).submit(long), hasLength(100));
    expect(container.read(productSearchControllerProvider).query!.q, 'ب' * 100);

    controller(container).textChanged('ج' * 150);
    expect(
      ProductSearchController.capQuery('ج' * 150),
      hasLength(ProductSearchController.maxQueryLength),
    );
    expect(ProductSearchController.capQuery('ab'), 'ab');
    // A surrogate pair straddling the limit is dropped, not split.
    final emoji = '${'a' * 99}😀';
    expect(emoji.length, 101);
    expect(ProductSearchController.capQuery(emoji), 'a' * 99);
    // Spaces left at the cut are trimmed.
    expect(ProductSearchController.capQuery('${'a' * 99} b'), 'a' * 99);
  });

  group('history', () {
    test(
      'a failing store is best effort: the current list stays, no error',
      () async {
        final failing = _FailingHistory(['شاي']);
        final container = ProviderContainer(
          overrides: [
            catalogRepositoryProvider.overrideWithValue(catalog),
            searchHistoryProvider.overrideWithValue(failing),
          ],
        );
        addTearDown(container.dispose);
        final sub = container.listen(
          searchHistoryControllerProvider,
          (_, _) {},
        );
        addTearDown(sub.close);
        await container.read(searchHistoryControllerProvider.future);
        final notifier = container.read(
          searchHistoryControllerProvider.notifier,
        );

        await notifier.add('جبنة');
        await notifier.remove('شاي');
        await notifier.clear();

        final state = container.read(searchHistoryControllerProvider);
        expect(state.hasError, isFalse);
        expect(state.value, ['شاي']);
      },
    );

    test('add/remove/clear through the controller, newest first, max 10, '
        'no duplicates', () async {
      final container = catalogContainer();
      final sub = container.listen(searchHistoryControllerProvider, (_, _) {});
      addTearDown(sub.close);
      final notifier = container.read(searchHistoryControllerProvider.notifier);
      await container.read(searchHistoryControllerProvider.future);

      for (var i = 1; i <= 11; i++) {
        await notifier.add('q$i');
      }
      await notifier.add('q5');
      var list = container.read(searchHistoryControllerProvider).value!;
      expect(list, hasLength(10));
      expect(list.first, 'q5');
      expect(list.where((q) => q == 'q5'), hasLength(1));

      await notifier.remove('q5');
      list = container.read(searchHistoryControllerProvider).value!;
      expect(list, isNot(contains('q5')));

      await notifier.clear();
      expect(container.read(searchHistoryControllerProvider).value, isEmpty);
    });

    test('cleared when the auth state becomes Unauthenticated', () async {
      history = InMemorySearchHistory(['جبنة', 'شاي']);
      final container = makeContainer(
        auth: MockAuthRepository(),
        profile: MockProfileRepository(),
        tokens: InMemoryTokenStore(),
        overrides: [
          catalogRepositoryProvider.overrideWithValue(catalog),
          searchHistoryProvider.overrideWithValue(history),
        ],
      );
      final guard = container.listen(
        searchHistorySessionGuardProvider,
        (_, _) {},
      );
      addTearDown(guard.close);
      final sub = container.listen(searchHistoryControllerProvider, (_, _) {});
      addTearDown(sub.close);

      await container
          .read(authControllerProvider.notifier)
          .signedIn(testSession(profileComplete: true));
      expect(await container.read(searchHistoryControllerProvider.future), [
        'جبنة',
        'شاي',
      ]);
      expect(history.clears, 0);

      container
          .read(authControllerProvider.notifier)
          .sessionEnded(const SessionEnd(SessionEndReason.refreshRejected));
      await Future<void>.delayed(Duration.zero);
      await Future<void>.delayed(Duration.zero);

      expect(history.clears, 1);
      expect(
        await container.read(searchHistoryControllerProvider.future),
        isEmpty,
      );
    });
  });
}

/// Loads [entries] but fails every write (e.g. SharedPreferences errors).
class _FailingHistory extends InMemorySearchHistory {
  _FailingHistory(super.initial);

  @override
  Future<List<String>> add(String query) => Future.error(StateError('disk'));

  @override
  Future<List<String>> remove(String query) => Future.error(StateError('disk'));

  @override
  Future<void> clear() => Future.error(StateError('disk'));
}
