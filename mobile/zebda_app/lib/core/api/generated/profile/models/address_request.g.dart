// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'address_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AddressRequest _$AddressRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['label', 'governorate', 'cityArea', 'street'],
    disallowNullValues: const [
      'label',
      'governorate',
      'cityArea',
      'street',
      'isDefault',
    ],
  );
  return AddressRequest(
    label: json['label'] as String,
    governorate: json['governorate'] as String,
    cityArea: json['cityArea'] as String,
    street: json['street'] as String,
    building: json['building'] as String?,
    floor: json['floor'] as String?,
    apartment: json['apartment'] as String?,
    landmark: json['landmark'] as String?,
    latitude: json['latitude'] as num?,
    longitude: json['longitude'] as num?,
    isDefault: AddressRequest._presentValue(json, 'isDefault') == null
        ? false
        : AddressRequest._read_isDefault(
            AddressRequest._presentValue(json, 'isDefault') as Object,
          ),
    additionalProperties:
        AddressRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : AddressRequest._readExtras(
            AddressRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$AddressRequestToJson(AddressRequest instance) =>
    <String, dynamic>{
      'label': instance.label,
      'governorate': instance.governorate,
      'cityArea': instance.cityArea,
      'street': instance.street,
      'building': ?instance.building,
      'floor': ?instance.floor,
      'apartment': ?instance.apartment,
      'landmark': ?instance.landmark,
      'latitude': ?instance.latitude,
      'longitude': ?instance.longitude,
      'isDefault': ?AddressRequest._write_isDefault(instance.isDefault),
    };
