// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'update_me_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

UpdateMeRequest _$UpdateMeRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['fullName'],
    disallowNullValues: const ['fullName'],
  );
  return UpdateMeRequest(
    fullName: json['fullName'] as String,
    email: json['email'] as String?,
    additionalProperties:
        UpdateMeRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : UpdateMeRequest._readExtras(
            UpdateMeRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$UpdateMeRequestToJson(UpdateMeRequest instance) =>
    <String, dynamic>{'fullName': instance.fullName, 'email': ?instance.email};
