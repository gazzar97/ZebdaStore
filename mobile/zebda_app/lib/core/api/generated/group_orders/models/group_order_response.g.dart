// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_order_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupOrderResponse _$GroupOrderResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'status',
      'inviteCode',
      'inviteUrl',
      'expiresAt',
      'secondsRemaining',
      'campaign',
      'organiser',
      'viewerRole',
      'viewerMemberId',
      'canManage',
      'memberCount',
      'maxMembers',
      'members',
      'reward',
      'totals',
      'organiserLimitReached',
      'noRewardText',
      'orderId',
      'orderStatus',
    ],
    disallowNullValues: const [
      'id',
      'status',
      'inviteCode',
      'expiresAt',
      'secondsRemaining',
      'campaign',
      'organiser',
      'viewerRole',
      'viewerMemberId',
      'canManage',
      'memberCount',
      'maxMembers',
      'members',
    ],
  );
  return GroupOrderResponse(
    id: json['id'] as String,
    status: GroupOrderResponse._read_status(json['status']),
    inviteCode: json['inviteCode'] as String,
    inviteUrl: json['inviteUrl'] as String?,
    expiresAt: GroupOrderResponse._read_expiresAt(json['expiresAt']),
    secondsRemaining: GroupOrderResponse._read_secondsRemaining(
      json['secondsRemaining'],
    ),
    campaign: GroupCampaign.fromJson(json['campaign'] as Map<String, dynamic>),
    organiser: GroupOrganiser.fromJson(
      json['organiser'] as Map<String, dynamic>,
    ),
    viewerRole: GroupOrderResponse._read_viewerRole(json['viewerRole']),
    viewerMemberId: json['viewerMemberId'] as String,
    canManage: json['canManage'] as bool,
    memberCount: GroupOrderResponse._read_memberCount(json['memberCount']),
    maxMembers: GroupOrderResponse._read_maxMembers(json['maxMembers']),
    members: (json['members'] as List<dynamic>)
        .map((e) => GroupMember.fromJson(e as Map<String, dynamic>))
        .toList(),
    reward: json['reward'] == null
        ? null
        : GroupReward.fromJson(json['reward'] as Map<String, dynamic>),
    totals: json['totals'] == null
        ? null
        : GroupTotals.fromJson(json['totals'] as Map<String, dynamic>),
    organiserLimitReached: json['organiserLimitReached'] as bool?,
    noRewardText: json['noRewardText'] as String?,
    orderId: json['orderId'] as String?,
    orderStatus: GroupOrderResponse._read_orderStatus(json['orderStatus']),
    additionalProperties:
        GroupOrderResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupOrderResponse._readExtras(
            GroupOrderResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupOrderResponseToJson(
  GroupOrderResponse instance,
) => <String, dynamic>{
  'id': instance.id,
  'status': ?GroupOrderResponse._write_status(instance.status),
  'inviteCode': instance.inviteCode,
  'inviteUrl': instance.inviteUrl,
  'expiresAt': ?GroupOrderResponse._write_expiresAt(instance.expiresAt),
  'secondsRemaining': ?GroupOrderResponse._write_secondsRemaining(
    instance.secondsRemaining,
  ),
  'campaign': instance.campaign.toJson(),
  'organiser': instance.organiser.toJson(),
  'viewerRole': ?GroupOrderResponse._write_viewerRole(instance.viewerRole),
  'viewerMemberId': instance.viewerMemberId,
  'canManage': instance.canManage,
  'memberCount': ?GroupOrderResponse._write_memberCount(instance.memberCount),
  'maxMembers': ?GroupOrderResponse._write_maxMembers(instance.maxMembers),
  'members': instance.members.map((e) => e.toJson()).toList(),
  'reward': instance.reward?.toJson(),
  'totals': instance.totals?.toJson(),
  'organiserLimitReached': instance.organiserLimitReached,
  'noRewardText': instance.noRewardText,
  'orderId': instance.orderId,
  'orderStatus': GroupOrderResponse._write_orderStatus(instance.orderStatus),
};
