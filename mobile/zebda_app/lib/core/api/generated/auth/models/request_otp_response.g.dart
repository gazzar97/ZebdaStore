// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'request_otp_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RequestOtpResponse _$RequestOtpResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'challengeId',
      'expiresInSeconds',
      'resendAfterSeconds',
      'maskedPhone',
    ],
    disallowNullValues: const [
      'challengeId',
      'expiresInSeconds',
      'resendAfterSeconds',
      'maskedPhone',
    ],
  );
  return RequestOtpResponse(
    challengeId: json['challengeId'] as String,
    expiresInSeconds: RequestOtpResponse._read_expiresInSeconds(
      json['expiresInSeconds'],
    ),
    resendAfterSeconds: RequestOtpResponse._read_resendAfterSeconds(
      json['resendAfterSeconds'],
    ),
    maskedPhone: json['maskedPhone'] as String,
    additionalProperties:
        RequestOtpResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : RequestOtpResponse._readExtras(
            RequestOtpResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$RequestOtpResponseToJson(RequestOtpResponse instance) =>
    <String, dynamic>{
      'challengeId': instance.challengeId,
      'expiresInSeconds': ?RequestOtpResponse._write_expiresInSeconds(
        instance.expiresInSeconds,
      ),
      'resendAfterSeconds': ?RequestOtpResponse._write_resendAfterSeconds(
        instance.resendAfterSeconds,
      ),
      'maskedPhone': instance.maskedPhone,
    };
