// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'register_device_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RegisterDeviceRequest _$RegisterDeviceRequestFromJson(
  Map<String, dynamic> json,
) {
  $checkKeys(
    json,
    requiredKeys: const ['deviceId', 'platform'],
    disallowNullValues: const ['deviceId', 'platform'],
  );
  return RegisterDeviceRequest(
    deviceId: json['deviceId'] as String,
    platform: RegisterDeviceRequest._read_platform(json['platform']),
    fcmToken: json['fcmToken'] as String?,
    additionalProperties:
        RegisterDeviceRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : RegisterDeviceRequest._readExtras(
            RegisterDeviceRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$RegisterDeviceRequestToJson(
  RegisterDeviceRequest instance,
) => <String, dynamic>{
  'deviceId': instance.deviceId,
  'platform': ?RegisterDeviceRequest._write_platform(instance.platform),
  'fcmToken': ?instance.fcmToken,
};
