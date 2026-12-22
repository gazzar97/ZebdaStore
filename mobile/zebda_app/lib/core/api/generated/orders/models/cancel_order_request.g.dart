// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'cancel_order_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CancelOrderRequest _$CancelOrderRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['reason'],
    disallowNullValues: const ['reason'],
  );
  return CancelOrderRequest(
    reason: json['reason'] as String,
    additionalProperties:
        CancelOrderRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : CancelOrderRequest._readExtras(
            CancelOrderRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$CancelOrderRequestToJson(CancelOrderRequest instance) =>
    <String, dynamic>{'reason': instance.reason};
