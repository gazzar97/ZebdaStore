import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/orders/domain/orders.dart';
import 'package:zebda_app/features/orders/presentation/orders_list_controller.dart';
import 'package:zebda_app/features/orders/presentation/orders_providers.dart';

import '../../support/orders_fakes.dart';

/// AC 7 (list part): M17 paging, retry of a failed page, refresh and the
/// fresh load on every visit (autoDispose, relied on by checkout in C3).
void main() {
  late MockOrdersRepository orders;
  late ProviderContainer container;

  setUp(() {
    orders = MockOrdersRepository();
    container = ProviderContainer(
      overrides: [ordersRepositoryProvider.overrideWithValue(orders)],
    );
    addTearDown(container.dispose);
  });

  void stubPage(int page, Future<OrdersPage> Function() answer) {
    when(() => orders.list(page: page, pageSize: 20))
        .thenAnswer((_) => answer());
  }

  ProviderSubscription<AsyncValue<PagedOrders>> listen() =>
      container.listen(ordersListControllerProvider, (_, _) {});

  Future<PagedOrders> load() async {
    final sub = listen();
    addTearDown(sub.close);
    return container.read(ordersListControllerProvider.future);
  }

  OrdersListController notifier() =>
      container.read(ordersListControllerProvider.notifier);

  PagedOrders current() => container.read(ordersListControllerProvider).value!;

  test('first page of 20; hasMore by totalCount', () async {
    stubPage(
      1,
      () async => testOrdersPage(testOrderSummaries(20), totalCount: 25),
    );

    final state = await load();

    expect(state.items, hasLength(20));
    expect(state.page, 1);
    expect(state.hasMore, isTrue);
    verify(() => orders.list(page: 1, pageSize: 20)).called(1);
  });

  test('loadMore appends page 2 and stops at totalCount', () async {
    stubPage(
      1,
      () async => testOrdersPage(testOrderSummaries(20), totalCount: 25),
    );
    stubPage(
      2,
      () async => testOrdersPage(
        testOrderSummaries(5, start: 21),
        page: 2,
        totalCount: 25,
      ),
    );
    await load();

    await notifier().loadMore();

    expect(current().items, hasLength(25));
    expect(current().items.last.id, 'o-25');
    expect(current().hasMore, isFalse);
    await notifier().loadMore();
    verifyNever(() => orders.list(page: 3, pageSize: 20));
  });

  test('concurrent loadMore calls fetch the next page once', () async {
    final page2 = Completer<OrdersPage>();
    stubPage(
      1,
      () async => testOrdersPage(testOrderSummaries(20), totalCount: 40),
    );
    stubPage(2, () => page2.future);
    await load();

    final a = notifier().loadMore();
    final b = notifier().loadMore();
    expect(current().isLoadingMore, isTrue);
    page2.complete(
      testOrdersPage(
        testOrderSummaries(20, start: 21),
        page: 2,
        totalCount: 40,
      ),
    );
    await Future.wait([a, b]);

    verify(() => orders.list(page: 2, pageSize: 20)).called(1);
    expect(current().items, hasLength(40));
  });

  test('a failed page keeps the items; loadMore is blocked until '
      'retryLoadMore succeeds', () async {
    var calls = 0;
    stubPage(
      1,
      () async => testOrdersPage(testOrderSummaries(20), totalCount: 25),
    );
    stubPage(2, () async {
      calls++;
      if (calls == 1) {
        throw const NetworkFailure();
      }
      return testOrdersPage(
        testOrderSummaries(5, start: 21),
        page: 2,
        totalCount: 25,
      );
    });
    await load();

    await notifier().loadMore();
    expect(current().items, hasLength(20));
    expect(current().loadMoreError, isA<NetworkFailure>());
    expect(current().isLoadingMore, isFalse);

    await notifier().loadMore();
    expect(calls, 1, reason: 'loadMore does not retry a failed page');

    await notifier().retryLoadMore();
    expect(calls, 2);
    expect(current().items, hasLength(25));
    expect(current().loadMoreError, isNull);
  });

  test('retryLoadMore is a no-op while page 1 reloads', () async {
    final reload = Completer<OrdersPage>();
    var first = true;
    stubPage(1, () {
      if (first) {
        first = false;
        return Future.value(
          testOrdersPage(testOrderSummaries(20), totalCount: 25),
        );
      }
      return reload.future;
    });
    stubPage(2, () async => throw const NetworkFailure());
    await load();
    await notifier().loadMore();

    final refreshing = notifier().refresh();
    await notifier().retryLoadMore();
    verify(() => orders.list(page: 2, pageSize: 20)).called(1);

    reload.complete(testOrdersPage(testOrderSummaries(3), totalCount: 3));
    await refreshing;
    expect(current().items, hasLength(3));
  });

  test('a page that completes after a refresh is ignored', () async {
    final page2 = Completer<OrdersPage>();
    stubPage(
      1,
      () async => testOrdersPage(testOrderSummaries(20), totalCount: 40),
    );
    stubPage(2, () => page2.future);
    await load();

    final more = notifier().loadMore();
    await notifier().refresh();
    page2.complete(
      testOrdersPage(
        testOrderSummaries(20, start: 21),
        page: 2,
        totalCount: 40,
      ),
    );
    await more;

    expect(current().items, hasLength(20));
    expect(current().page, 1);
  });

  test('an empty next page ends paging', () async {
    stubPage(
      1,
      () async => testOrdersPage(testOrderSummaries(20), totalCount: 30),
    );
    stubPage(2, () async => testOrdersPage(const [], page: 2, totalCount: 30));
    await load();

    await notifier().loadMore();

    expect(current().hasMore, isFalse);
  });

  test('refresh failure is thrown and becomes the error state', () async {
    var fail = false;
    stubPage(1, () async {
      if (fail) {
        throw const NetworkFailure();
      }
      return testOrdersPage(testOrderSummaries(2));
    });
    await load();
    fail = true;

    await expectLater(notifier().refresh(), throwsA(isA<NetworkFailure>()));
    expect(container.read(ordersListControllerProvider).hasError, isTrue);
  });

  test('auto-disposed: a new visit loads page 1 again', () async {
    stubPage(1, () async => testOrdersPage(testOrderSummaries(2)));
    final sub = listen();
    await container.read(ordersListControllerProvider.future);
    sub.close();
    await Future<void>.delayed(Duration.zero);

    final again = listen();
    addTearDown(again.close);
    await container.read(ordersListControllerProvider.future);

    verify(() => orders.list(page: 1, pageSize: 20)).called(2);
  });
}
