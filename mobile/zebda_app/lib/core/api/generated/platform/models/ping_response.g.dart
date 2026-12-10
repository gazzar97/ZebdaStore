// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'ping_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PingResponse _$PingResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['status', 'serverTime'],
    disallowNullValues: const ['status', 'serverTime'],
  );
  return PingResponse(
    status: json['status'] as String,
    serverTime: PingResponse._read_serverTime(json['serverTime']),
    additionalProperties:
        PingResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : PingResponse._readExtras(
            PingResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$PingResponseToJson(PingResponse instance) =>
    <String, dynamic>{
      'status': instance.status,
      'serverTime': ?PingResponse._write_serverTime(instance.serverTime),
    };
