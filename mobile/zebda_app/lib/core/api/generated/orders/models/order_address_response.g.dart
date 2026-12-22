// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'order_address_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

OrderAddressResponse _$OrderAddressResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'label',
      'governorate',
      'cityArea',
      'street',
      'building',
      'floor',
      'apartment',
      'landmark',
    ],
    disallowNullValues: const ['label', 'governorate', 'cityArea'],
  );
  return OrderAddressResponse(
    label: json['label'] as String,
    governorate: json['governorate'] as String,
    cityArea: json['cityArea'] as String,
    street: json['street'] as String?,
    building: json['building'] as String?,
    floor: json['floor'] as String?,
    apartment: json['apartment'] as String?,
    landmark: json['landmark'] as String?,
    additionalProperties:
        OrderAddressResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : OrderAddressResponse._readExtras(
            OrderAddressResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$OrderAddressResponseToJson(
  OrderAddressResponse instance,
) => <String, dynamic>{
  'label': instance.label,
  'governorate': instance.governorate,
  'cityArea': instance.cityArea,
  'street': instance.street,
  'building': instance.building,
  'floor': instance.floor,
  'apartment': instance.apartment,
  'landmark': instance.landmark,
};
