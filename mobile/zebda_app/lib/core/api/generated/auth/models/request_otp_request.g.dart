// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'request_otp_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RequestOtpRequest _$RequestOtpRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['phone'],
    disallowNullValues: const ['phone'],
  );
  return RequestOtpRequest(
    phone: json['phone'] as String,
    additionalProperties:
        RequestOtpRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : RequestOtpRequest._readExtras(
            RequestOtpRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$RequestOtpRequestToJson(RequestOtpRequest instance) =>
    <String, dynamic>{'phone': instance.phone};
