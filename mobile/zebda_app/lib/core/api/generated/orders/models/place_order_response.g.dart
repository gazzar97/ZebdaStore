// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'place_order_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PlaceOrderResponse _$PlaceOrderResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['orderId', 'orderNumber', 'status', 'total'],
    disallowNullValues: const ['orderId', 'orderNumber', 'status', 'total'],
  );
  return PlaceOrderResponse(
    orderId: json['orderId'] as String,
    orderNumber: json['orderNumber'] as String,
    status: PlaceOrderResponse._read_status(json['status']),
    total: PlaceOrderResponse._read_total(json['total']),
    additionalProperties:
        PlaceOrderResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : PlaceOrderResponse._readExtras(
            PlaceOrderResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$PlaceOrderResponseToJson(PlaceOrderResponse instance) =>
    <String, dynamic>{
      'orderId': instance.orderId,
      'orderNumber': instance.orderNumber,
      'status': ?PlaceOrderResponse._write_status(instance.status),
      'total': ?PlaceOrderResponse._write_total(instance.total),
    };
