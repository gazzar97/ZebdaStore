import '../../../core/api/generated/zebda_api_client.dart' as api;
import '../../../core/network/helpers.dart';
import '../domain/orders.dart';

/// [OrdersRepository] over the generated `Orders` client. DTO -> domain
/// mapping only; statuses, amounts, the timeline and `canCancel` are the
/// API's. An unknown enum value on the wire fails inside the generated
/// client, so the whole call ends as `UnexpectedFailure` (D-040, baseline).
final class ApiOrdersRepository implements OrdersRepository {
  const ApiOrdersRepository(this._client);

  final api.ZebdaApiClient _client;

  @override
  Future<OrdersPage> list({
    required int page,
    required int pageSize,
    OrderStatus? status,
  }) => guardApi(() async {
    final r = await _client.orders.listOrders(
      page: page,
      pageSize: pageSize,
      status: status == null ? null : _statusToApi(status),
    );
    return OrdersPage(
      items: List.unmodifiable(r.items.map(_summary)),
      page: r.page,
      pageSize: r.pageSize,
      totalCount: r.totalCount,
    );
  });

  @override
  Future<OrderDetails> get(String id) =>
      guardApi(() async => _details(await _client.orders.getOrder(id: id)));

  @override
  Future<void> cancel(String id, String reason) => guardApi(
    () => _client.orders.cancelOrder(
      id: id,
      body: api.CancelOrderRequest(reason: reason),
    ),
  );

  static OrderSummary _summary(api.OrderSummary r) => OrderSummary(
    id: r.id,
    orderNumber: r.orderNumber,
    status: _status(r.status),
    placedAt: r.placedAt.toUtc(),
    total: r.total,
    itemCount: r.itemCount,
    imageUrl: r.imageUrl,
  );

  static OrderDetails _details(api.OrderDetails r) => OrderDetails(
    id: r.id,
    orderNumber: r.orderNumber,
    status: _status(r.status),
    placedAt: r.placedAt.toUtc(),
    items: List.unmodifiable(r.items.map(_line)),
    discounts: List.unmodifiable(r.discounts.map(_discount)),
    subtotal: r.subtotal,
    discountTotal: r.discountTotal,
    creditApplied: r.creditApplied,
    deliveryFee: r.deliveryFee,
    total: r.total,
    promoCode: r.promoCode,
    notes: r.notes,
    deliveryAddress: _address(r.deliveryAddress),
    timeline: List.unmodifiable(
      r.timeline.map(
        (e) => TimelineStep(status: _status(e.status), at: e.at.toUtc()),
      ),
    ),
    canCancel: r.canCancel,
    cancellationReason: r.cancellationReason,
  );

  static OrderLine _line(api.OrderItemResponse r) => OrderLine(
    variantId: r.variantId,
    productId: r.productId,
    productName: r.productName,
    variantName: r.variantName,
    imageUrl: r.imageUrl,
    quantity: r.quantity,
    unitPrice: r.unitPrice,
    unitSalePrice: r.unitSalePrice,
    lineSubtotal: r.lineSubtotal,
  );

  static OrderDiscountLine _discount(
    api.OrderDiscountResponse r,
  ) => OrderDiscountLine(
    source: switch (r.source) {
      api.OrderDiscountSource.promotion => OrderDiscountSource.promotion,
      api.OrderDiscountSource.promoCode => OrderDiscountSource.promoCode,
      api.OrderDiscountSource.groupReward => OrderDiscountSource.groupReward,
      api.OrderDiscountSource.rewardCredit => OrderDiscountSource.rewardCredit,
    },
    label: r.label,
    amount: r.amount,
  );

  static OrderAddress _address(api.OrderAddressResponse r) => OrderAddress(
    label: r.label,
    governorate: r.governorate,
    cityArea: r.cityArea,
    street: r.street,
    building: r.building,
    floor: r.floor,
    apartment: r.apartment,
    landmark: r.landmark,
  );

  static OrderStatus _status(api.OrderStatus s) => switch (s) {
    api.OrderStatus.pending => OrderStatus.pending,
    api.OrderStatus.confirmed => OrderStatus.confirmed,
    api.OrderStatus.preparing => OrderStatus.preparing,
    api.OrderStatus.outForDelivery => OrderStatus.outForDelivery,
    api.OrderStatus.delivered => OrderStatus.delivered,
    api.OrderStatus.cancelled => OrderStatus.cancelled,
    api.OrderStatus.returned => OrderStatus.returned,
  };

  /// `null` (no filter) for [OrderStatus.unknown], which has no wire value.
  static api.OrderStatus? _statusToApi(OrderStatus s) => switch (s) {
    OrderStatus.pending => api.OrderStatus.pending,
    OrderStatus.confirmed => api.OrderStatus.confirmed,
    OrderStatus.preparing => api.OrderStatus.preparing,
    OrderStatus.outForDelivery => api.OrderStatus.outForDelivery,
    OrderStatus.delivered => api.OrderStatus.delivered,
    OrderStatus.cancelled => api.OrderStatus.cancelled,
    OrderStatus.returned => api.OrderStatus.returned,
    OrderStatus.unknown => null,
  };
}
