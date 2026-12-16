// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'set_my_password_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SetMyPasswordRequest _$SetMyPasswordRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['newPassword'],
    disallowNullValues: const ['newPassword'],
  );
  return SetMyPasswordRequest(
    newPassword: json['newPassword'] as String,
    currentPassword: json['currentPassword'] as String?,
    additionalProperties:
        SetMyPasswordRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : SetMyPasswordRequest._readExtras(
            SetMyPasswordRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$SetMyPasswordRequestToJson(
  SetMyPasswordRequest instance,
) => <String, dynamic>{
  'newPassword': instance.newPassword,
  'currentPassword': ?instance.currentPassword,
};
