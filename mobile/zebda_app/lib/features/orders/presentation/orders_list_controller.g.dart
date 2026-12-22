// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'orders_list_controller.dart';

// **************************************************************************
// RiverpodGenerator
// **************************************************************************

// GENERATED CODE - DO NOT MODIFY BY HAND
// ignore_for_file: type=lint, type=warning
/// M17: the customer's orders, newest first (API order), [pageSize] per
/// page. Auto-disposed, so every visit to M17 loads fresh (checkout relies
/// on this to show a just-placed order).

@ProviderFor(OrdersListController)
final ordersListControllerProvider = OrdersListControllerProvider._();

/// M17: the customer's orders, newest first (API order), [pageSize] per
/// page. Auto-disposed, so every visit to M17 loads fresh (checkout relies
/// on this to show a just-placed order).
final class OrdersListControllerProvider
    extends $AsyncNotifierProvider<OrdersListController, PagedOrders> {
  /// M17: the customer's orders, newest first (API order), [pageSize] per
  /// page. Auto-disposed, so every visit to M17 loads fresh (checkout relies
  /// on this to show a just-placed order).
  OrdersListControllerProvider._()
    : super(
        from: null,
        argument: null,
        retry: noRetry,
        name: r'ordersListControllerProvider',
        isAutoDispose: true,
        dependencies: null,
        $allTransitiveDependencies: null,
      );

  @override
  String debugGetCreateSourceHash() => _$ordersListControllerHash();

  @$internal
  @override
  OrdersListController create() => OrdersListController();
}

String _$ordersListControllerHash() =>
    r'e279a737804c6d8aa9a0d6959c06c2af30074b75';

/// M17: the customer's orders, newest first (API order), [pageSize] per
/// page. Auto-disposed, so every visit to M17 loads fresh (checkout relies
/// on this to show a just-placed order).

abstract class _$OrdersListController extends $AsyncNotifier<PagedOrders> {
  FutureOr<PagedOrders> build();
  @$mustCallSuper
  @override
  WhenComplete runBuild() {
    final ref = this.ref as $Ref<AsyncValue<PagedOrders>, PagedOrders>;
    final element =
        ref.element
            as $ClassProviderElement<
              AnyNotifier<AsyncValue<PagedOrders>, PagedOrders>,
              AsyncValue<PagedOrders>,
              Object?,
              Object?
            >;
    return element.handleCreate(ref, build);
  }
}
