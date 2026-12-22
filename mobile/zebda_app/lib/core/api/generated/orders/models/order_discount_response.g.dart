// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'order_discount_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

OrderDiscountResponse _$OrderDiscountResponseFromJson(
  Map<String, dynamic> json,
) {
  $checkKeys(
    json,
    requiredKeys: const ['source', 'label', 'amount'],
    disallowNullValues: const ['source', 'label', 'amount'],
  );
  return OrderDiscountResponse(
    source: OrderDiscountResponse._read_source(json['source']),
    label: json['label'] as String,
    amount: OrderDiscountResponse._read_amount(json['amount']),
    additionalProperties:
        OrderDiscountResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : OrderDiscountResponse._readExtras(
            OrderDiscountResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$OrderDiscountResponseToJson(
  OrderDiscountResponse instance,
) => <String, dynamic>{
  'source': ?OrderDiscountResponse._write_source(instance.source),
  'label': instance.label,
  'amount': ?OrderDiscountResponse._write_amount(instance.amount),
};
