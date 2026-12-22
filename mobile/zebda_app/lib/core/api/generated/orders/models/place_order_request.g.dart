// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'place_order_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PlaceOrderRequest _$PlaceOrderRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['addressId', 'expectedTotal'],
    disallowNullValues: const ['addressId', 'expectedTotal'],
  );
  return PlaceOrderRequest(
    addressId: json['addressId'] as String,
    promoCode: json['promoCode'] as String?,
    useCredit: json['useCredit'] as bool?,
    notes: json['notes'] as String?,
    expectedTotal: PlaceOrderRequest._read_expectedTotal(json['expectedTotal']),
    additionalProperties:
        PlaceOrderRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : PlaceOrderRequest._readExtras(
            PlaceOrderRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$PlaceOrderRequestToJson(PlaceOrderRequest instance) =>
    <String, dynamic>{
      'addressId': instance.addressId,
      'promoCode': ?instance.promoCode,
      'useCredit': ?instance.useCredit,
      'notes': ?instance.notes,
      'expectedTotal': ?PlaceOrderRequest._write_expectedTotal(
        instance.expectedTotal,
      ),
    };
