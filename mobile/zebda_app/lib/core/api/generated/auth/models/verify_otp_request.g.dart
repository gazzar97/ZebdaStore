// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'verify_otp_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

VerifyOtpRequest _$VerifyOtpRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['challengeId', 'code', 'deviceId', 'platform'],
    disallowNullValues: const ['challengeId', 'code', 'deviceId', 'platform'],
  );
  return VerifyOtpRequest(
    challengeId: json['challengeId'] as String,
    code: json['code'] as String,
    deviceId: json['deviceId'] as String,
    platform: VerifyOtpRequest._read_platform(json['platform']),
    additionalProperties:
        VerifyOtpRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : VerifyOtpRequest._readExtras(
            VerifyOtpRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$VerifyOtpRequestToJson(VerifyOtpRequest instance) =>
    <String, dynamic>{
      'challengeId': instance.challengeId,
      'code': instance.code,
      'deviceId': instance.deviceId,
      'platform': ?VerifyOtpRequest._write_platform(instance.platform),
    };
