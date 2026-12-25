// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_order_summary.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupOrderSummary _$GroupOrderSummaryFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'campaignTitle',
      'organiserFirstName',
      'viewerRole',
      'status',
      'memberCount',
      'expiresAt',
      'secondsRemaining',
      'createdAt',
    ],
    disallowNullValues: const [
      'id',
      'campaignTitle',
      'organiserFirstName',
      'viewerRole',
      'status',
      'memberCount',
      'expiresAt',
      'secondsRemaining',
      'createdAt',
    ],
  );
  return GroupOrderSummary(
    id: json['id'] as String,
    campaignTitle: json['campaignTitle'] as String,
    organiserFirstName: json['organiserFirstName'] as String,
    viewerRole: GroupOrderSummary._read_viewerRole(json['viewerRole']),
    status: GroupOrderSummary._read_status(json['status']),
    memberCount: GroupOrderSummary._read_memberCount(json['memberCount']),
    expiresAt: GroupOrderSummary._read_expiresAt(json['expiresAt']),
    secondsRemaining: GroupOrderSummary._read_secondsRemaining(
      json['secondsRemaining'],
    ),
    createdAt: GroupOrderSummary._read_createdAt(json['createdAt']),
    additionalProperties:
        GroupOrderSummary._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupOrderSummary._readExtras(
            GroupOrderSummary._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupOrderSummaryToJson(
  GroupOrderSummary instance,
) => <String, dynamic>{
  'id': instance.id,
  'campaignTitle': instance.campaignTitle,
  'organiserFirstName': instance.organiserFirstName,
  'viewerRole': ?GroupOrderSummary._write_viewerRole(instance.viewerRole),
  'status': ?GroupOrderSummary._write_status(instance.status),
  'memberCount': ?GroupOrderSummary._write_memberCount(instance.memberCount),
  'expiresAt': ?GroupOrderSummary._write_expiresAt(instance.expiresAt),
  'secondsRemaining': ?GroupOrderSummary._write_secondsRemaining(
    instance.secondsRemaining,
  ),
  'createdAt': ?GroupOrderSummary._write_createdAt(instance.createdAt),
};
