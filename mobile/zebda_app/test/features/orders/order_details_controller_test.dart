import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/orders/domain/orders.dart';
import 'package:zebda_app/features/orders/presentation/order_details_controller.dart';
import 'package:zebda_app/features/orders/presentation/orders_list_controller.dart';
import 'package:zebda_app/features/orders/presentation/orders_providers.dart';

import '../../support/orders_fakes.dart';

/// AC 7 (details part): M18 load, reload and cancel.
void main() {
  late MockOrdersRepository orders;
  late ProviderContainer container;
  final provider = orderDetailsControllerProvider('o-1');

  setUp(() {
    orders = MockOrdersRepository();
    container = ProviderContainer(
      overrides: [ordersRepositoryProvider.overrideWithValue(orders)],
    );
    addTearDown(container.dispose);
  });

  Future<OrderDetails> load() async {
    final sub = container.listen(provider, (_, _) {});
    addTearDown(sub.close);
    return container.read(provider.future);
  }

  OrderDetailsController notifier() => container.read(provider.notifier);

  test('loads the order by id', () async {
    when(() => orders.get('o-1')).thenAnswer((_) async => testOrderDetails());

    final order = await load();

    expect(order.id, 'o-1');
    verify(() => orders.get('o-1')).called(1);
  });

  test('reload fetches again', () async {
    when(() => orders.get('o-1')).thenAnswer((_) async => testOrderDetails());
    await load();

    await notifier().reload();

    verify(() => orders.get('o-1')).called(2);
  });

  test('cancel sends the reason, then shows the reloaded order', () async {
    var cancelled = false;
    when(() => orders.get('o-1')).thenAnswer(
      (_) async => cancelled
          ? testOrderDetails(
              status: OrderStatus.cancelled,
              cancellationReason: 'غيرت رأيي',
            )
          : testOrderDetails(status: OrderStatus.pending, canCancel: true),
    );
    when(() => orders.cancel('o-1', 'غيرت رأيي')).thenAnswer((_) async {
      cancelled = true;
    });
    await load();

    await notifier().cancel('غيرت رأيي');

    verify(() => orders.cancel('o-1', 'غيرت رأيي')).called(1);
    expect(container.read(provider).value!.status, OrderStatus.cancelled);
  });

  group('M17 list after a cancel (C2 rework 1)', () {
    Future<void> loadList() async {
      final sub = container.listen(ordersListControllerProvider, (_, _) {});
      addTearDown(sub.close);
      await container.read(ordersListControllerProvider.future);
    }

    setUp(() {
      when(() => orders.list(page: 1, pageSize: 20))
          .thenAnswer((_) async => testOrdersPage([testOrderSummary()]));
      when(() => orders.get('o-1')).thenAnswer(
        (_) async =>
            testOrderDetails(status: OrderStatus.pending, canCancel: true),
      );
    });

    test('a successful cancel invalidates the list (it loads again)', () async {
      when(() => orders.cancel('o-1', 'x')).thenAnswer((_) async {});
      await loadList();
      await load();

      await notifier().cancel('x');
      await container.read(ordersListControllerProvider.future);

      verify(() => orders.list(page: 1, pageSize: 20)).called(2);
    });

    test('a failed cancel leaves the list alone', () async {
      when(() => orders.cancel('o-1', 'x')).thenThrow(
        const ApiProblem(status: 409, code: 'order.cannot_cancel', title: 't'),
      );
      await loadList();
      await load();

      await expectLater(notifier().cancel('x'), throwsA(isA<ApiProblem>()));
      await container.read(ordersListControllerProvider.future);

      verify(() => orders.list(page: 1, pageSize: 20)).called(1);
    });
  });

  test('a cancel failure is thrown and nothing is reloaded', () async {
    when(() => orders.get('o-1')).thenAnswer(
      (_) async =>
          testOrderDetails(status: OrderStatus.pending, canCancel: true),
    );
    when(() => orders.cancel(any(), any())).thenThrow(
      const ApiProblem(status: 409, code: 'order.cannot_cancel', title: 't'),
    );
    await load();

    await expectLater(
      notifier().cancel('x'),
      throwsA(isA<ApiProblem>().having((p) => p.status, 'status', 409)),
    );
    verify(() => orders.get('o-1')).called(1);
  });

  test('a failing reload after a successful cancel is not thrown (error '
      'state instead)', () async {
    var calls = 0;
    when(() => orders.get('o-1')).thenAnswer((_) async {
      calls++;
      if (calls > 1) {
        throw const NetworkFailure();
      }
      return testOrderDetails(status: OrderStatus.pending, canCancel: true);
    });
    when(() => orders.cancel(any(), any())).thenAnswer((_) async {});
    await load();

    await notifier().cancel('x');

    expect(container.read(provider).hasError, isTrue);
  });
}
