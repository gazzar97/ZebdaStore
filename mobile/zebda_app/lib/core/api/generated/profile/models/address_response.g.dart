// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'address_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

AddressResponse _$AddressResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'label',
      'governorate',
      'cityArea',
      'street',
      'building',
      'floor',
      'apartment',
      'landmark',
      'latitude',
      'longitude',
      'isDefault',
      'createdAt',
      'updatedAt',
    ],
    disallowNullValues: const [
      'id',
      'label',
      'governorate',
      'cityArea',
      'street',
      'isDefault',
      'createdAt',
      'updatedAt',
    ],
  );
  return AddressResponse(
    id: json['id'] as String,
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
    isDefault: json['isDefault'] as bool,
    createdAt: AddressResponse._read_createdAt(json['createdAt']),
    updatedAt: AddressResponse._read_updatedAt(json['updatedAt']),
    additionalProperties:
        AddressResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : AddressResponse._readExtras(
            AddressResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$AddressResponseToJson(AddressResponse instance) =>
    <String, dynamic>{
      'id': instance.id,
      'label': instance.label,
      'governorate': instance.governorate,
      'cityArea': instance.cityArea,
      'street': instance.street,
      'building': instance.building,
      'floor': instance.floor,
      'apartment': instance.apartment,
      'landmark': instance.landmark,
      'latitude': instance.latitude,
      'longitude': instance.longitude,
      'isDefault': instance.isDefault,
      'createdAt': ?AddressResponse._write_createdAt(instance.createdAt),
      'updatedAt': ?AddressResponse._write_updatedAt(instance.updatedAt),
    };
