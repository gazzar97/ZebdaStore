// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'order_summary.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

OrderSummary _$OrderSummaryFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'orderNumber',
      'status',
      'placedAt',
      'total',
      'itemCount',
      'imageUrl',
    ],
    disallowNullValues: const [
      'id',
      'orderNumber',
      'status',
      'placedAt',
      'total',
      'itemCount',
    ],
  );
  return OrderSummary(
    id: json['id'] as String,
    orderNumber: json['orderNumber'] as String,
    status: OrderSummary._read_status(json['status']),
    placedAt: OrderSummary._read_placedAt(json['placedAt']),
    total: OrderSummary._read_total(json['total']),
    itemCount: OrderSummary._read_itemCount(json['itemCount']),
    imageUrl: json['imageUrl'] as String?,
    additionalProperties:
        OrderSummary._extras(json, 'additionalProperties') == null
        ? const {}
        : OrderSummary._readExtras(
            OrderSummary._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$OrderSummaryToJson(OrderSummary instance) =>
    <String, dynamic>{
      'id': instance.id,
      'orderNumber': instance.orderNumber,
      'status': ?OrderSummary._write_status(instance.status),
      'placedAt': ?OrderSummary._write_placedAt(instance.placedAt),
      'total': ?OrderSummary._write_total(instance.total),
      'itemCount': ?OrderSummary._write_itemCount(instance.itemCount),
      'imageUrl': instance.imageUrl,
    };
