// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'order_details.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

OrderDetails _$OrderDetailsFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'orderNumber',
      'status',
      'placedAt',
      'items',
      'discounts',
      'subtotal',
      'discountTotal',
      'creditApplied',
      'deliveryFee',
      'total',
      'promoCode',
      'notes',
      'deliveryAddress',
      'timeline',
      'canCancel',
      'cancellationReason',
    ],
    disallowNullValues: const [
      'id',
      'orderNumber',
      'status',
      'placedAt',
      'items',
      'discounts',
      'subtotal',
      'discountTotal',
      'creditApplied',
      'deliveryFee',
      'total',
      'deliveryAddress',
      'timeline',
      'canCancel',
    ],
  );
  return OrderDetails(
    id: json['id'] as String,
    orderNumber: json['orderNumber'] as String,
    status: OrderDetails._read_status(json['status']),
    placedAt: OrderDetails._read_placedAt(json['placedAt']),
    items: (json['items'] as List<dynamic>)
        .map((e) => OrderItemResponse.fromJson(e as Map<String, dynamic>))
        .toList(),
    discounts: (json['discounts'] as List<dynamic>)
        .map((e) => OrderDiscountResponse.fromJson(e as Map<String, dynamic>))
        .toList(),
    subtotal: OrderDetails._read_subtotal(json['subtotal']),
    discountTotal: OrderDetails._read_discountTotal(json['discountTotal']),
    creditApplied: OrderDetails._read_creditApplied(json['creditApplied']),
    deliveryFee: OrderDetails._read_deliveryFee(json['deliveryFee']),
    total: OrderDetails._read_total(json['total']),
    promoCode: json['promoCode'] as String?,
    notes: json['notes'] as String?,
    deliveryAddress: OrderAddressResponse.fromJson(
      json['deliveryAddress'] as Map<String, dynamic>,
    ),
    timeline: (json['timeline'] as List<dynamic>)
        .map((e) => OrderTimelineEntry.fromJson(e as Map<String, dynamic>))
        .toList(),
    canCancel: json['canCancel'] as bool,
    cancellationReason: json['cancellationReason'] as String?,
    additionalProperties:
        OrderDetails._extras(json, 'additionalProperties') == null
        ? const {}
        : OrderDetails._readExtras(
            OrderDetails._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$OrderDetailsToJson(
  OrderDetails instance,
) => <String, dynamic>{
  'id': instance.id,
  'orderNumber': instance.orderNumber,
  'status': ?OrderDetails._write_status(instance.status),
  'placedAt': ?OrderDetails._write_placedAt(instance.placedAt),
  'items': instance.items.map((e) => e.toJson()).toList(),
  'discounts': instance.discounts.map((e) => e.toJson()).toList(),
  'subtotal': ?OrderDetails._write_subtotal(instance.subtotal),
  'discountTotal': ?OrderDetails._write_discountTotal(instance.discountTotal),
  'creditApplied': ?OrderDetails._write_creditApplied(instance.creditApplied),
  'deliveryFee': ?OrderDetails._write_deliveryFee(instance.deliveryFee),
  'total': ?OrderDetails._write_total(instance.total),
  'promoCode': instance.promoCode,
  'notes': instance.notes,
  'deliveryAddress': instance.deliveryAddress.toJson(),
  'timeline': instance.timeline.map((e) => e.toJson()).toList(),
  'canCancel': instance.canCancel,
  'cancellationReason': instance.cancellationReason,
};
