// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'password_login_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PasswordLoginRequest _$PasswordLoginRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['phone', 'password', 'deviceId', 'platform'],
    disallowNullValues: const ['phone', 'password', 'deviceId', 'platform'],
  );
  return PasswordLoginRequest(
    phone: json['phone'] as String,
    password: json['password'] as String,
    deviceId: json['deviceId'] as String,
    platform: PasswordLoginRequest._read_platform(json['platform']),
    additionalProperties:
        PasswordLoginRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : PasswordLoginRequest._readExtras(
            PasswordLoginRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$PasswordLoginRequestToJson(
  PasswordLoginRequest instance,
) => <String, dynamic>{
  'phone': instance.phone,
  'password': instance.password,
  'deviceId': instance.deviceId,
  'platform': ?PasswordLoginRequest._write_platform(instance.platform),
};
