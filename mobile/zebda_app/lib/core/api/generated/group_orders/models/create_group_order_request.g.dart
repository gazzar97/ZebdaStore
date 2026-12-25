// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'create_group_order_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CreateGroupOrderRequest _$CreateGroupOrderRequestFromJson(
  Map<String, dynamic> json,
) {
  $checkKeys(
    json,
    requiredKeys: const ['campaignId'],
    disallowNullValues: const ['campaignId'],
  );
  return CreateGroupOrderRequest(
    campaignId: json['campaignId'] as String,
    additionalProperties:
        CreateGroupOrderRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : CreateGroupOrderRequest._readExtras(
            CreateGroupOrderRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$CreateGroupOrderRequestToJson(
  CreateGroupOrderRequest instance,
) => <String, dynamic>{'campaignId': instance.campaignId};
