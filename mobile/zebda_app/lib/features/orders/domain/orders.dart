/// Orders (P4, ORD-05/08): the customer's own orders as the API reports
/// them. The app never decides a status, an amount, the timeline or whether
/// an order can be cancelled.
library;

/// Order status (06 §2.5, 09 A05).
enum OrderStatus {
  pending,
  confirmed,
  preparing,
  outForDelivery,
  delivered,
  cancelled,
  returned,

  /// Not sent by the P4 API (the generated client rejects unknown wire
  /// values, D-040); kept so widgets switch exhaustively and render a
  /// neutral «unknown» chip for future clients.
  unknown,
}

/// What a discount line came from.
enum OrderDiscountSource { promotion, promoCode, groupReward, rewardCredit }

/// One card of M17.
final class OrderSummary {
  const OrderSummary({
    required this.id,
    required this.orderNumber,
    required this.status,
    required this.placedAt,
    required this.total,
    required this.itemCount,
    this.imageUrl,
  });

  final String id;

  /// e.g. `ZB-260001`, shown as an LTR island.
  final String orderNumber;
  final OrderStatus status;

  /// UTC.
  final DateTime placedAt;

  /// Piastres.
  final int total;
  final int itemCount;
  final String? imageUrl;
}

/// One page of `GET /orders`.
final class OrdersPage {
  const OrdersPage({
    required this.items,
    required this.page,
    required this.pageSize,
    required this.totalCount,
  });

  final List<OrderSummary> items;
  final int page;
  final int pageSize;
  final int totalCount;
}

/// One item of M18 (prices as charged, piastres).
final class OrderLine {
  const OrderLine({
    required this.variantId,
    required this.productId,
    required this.productName,
    required this.variantName,
    required this.quantity,
    required this.unitPrice,
    required this.lineSubtotal,
    this.imageUrl,
    this.unitSalePrice,
  });

  final String variantId;
  final String productId;
  final String productName;
  final String variantName;
  final String? imageUrl;
  final int quantity;
  final int unitPrice;
  final int? unitSalePrice;
  final int lineSubtotal;
}

/// One discount of M18 (positive [amount]; shown as a negative amount).
final class OrderDiscountLine {
  const OrderDiscountLine({
    required this.source,
    required this.label,
    required this.amount,
  });

  final OrderDiscountSource source;
  final String label;
  final int amount;
}

/// The delivery address snapshot of an order; parts may be missing.
final class OrderAddress {
  const OrderAddress({
    required this.label,
    required this.governorate,
    required this.cityArea,
    this.street,
    this.building,
    this.floor,
    this.apartment,
    this.landmark,
  });

  final String label;
  final String governorate;
  final String cityArea;
  final String? street;
  final String? building;
  final String? floor;
  final String? apartment;
  final String? landmark;
}

/// A status the order reached, and when (UTC).
final class TimelineStep {
  const TimelineStep({required this.status, required this.at});

  final OrderStatus status;
  final DateTime at;
}

/// M18.
final class OrderDetails {
  const OrderDetails({
    required this.id,
    required this.orderNumber,
    required this.status,
    required this.placedAt,
    required this.items,
    required this.discounts,
    required this.subtotal,
    required this.discountTotal,
    required this.creditApplied,
    required this.deliveryFee,
    required this.total,
    required this.deliveryAddress,
    required this.timeline,
    required this.canCancel,
    this.promoCode,
    this.notes,
    this.cancellationReason,
  });

  final String id;
  final String orderNumber;
  final OrderStatus status;
  final DateTime placedAt;
  final List<OrderLine> items;
  final List<OrderDiscountLine> discounts;
  final int subtotal;
  final int discountTotal;
  final int creditApplied;
  final int deliveryFee;

  /// What the customer pays on delivery.
  final int total;
  final String? promoCode;
  final String? notes;
  final OrderAddress deliveryAddress;

  /// Reached statuses in order, as reported by the API.
  final List<TimelineStep> timeline;

  /// Decided by the API (`Pending`/`Confirmed` today).
  final bool canCancel;

  /// The customer's reason, when the order was cancelled.
  final String? cancellationReason;
}

/// `GET /orders`, `GET /orders/{id}`, `POST /orders/{id}/cancel`. Throws
/// `ApiFailure`.
abstract interface class OrdersRepository {
  Future<OrdersPage> list({
    required int page,
    required int pageSize,
    OrderStatus? status,
  });

  Future<OrderDetails> get(String id);

  /// [reason]: 1–300 characters.
  Future<void> cancel(String id, String reason);
}
