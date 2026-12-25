// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_invite_preview.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupInvitePreview _$GroupInvitePreviewFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'status',
      'organiserFirstName',
      'campaignTitle',
      'participationRuleText',
      'rewardText',
      'inviteeRewardText',
      'memberCount',
      'isFull',
      'expiresAt',
      'secondsRemaining',
    ],
    disallowNullValues: const [
      'status',
      'organiserFirstName',
      'campaignTitle',
      'participationRuleText',
      'rewardText',
      'memberCount',
      'isFull',
      'expiresAt',
      'secondsRemaining',
    ],
  );
  return GroupInvitePreview(
    status: GroupInvitePreview._read_status(json['status']),
    organiserFirstName: json['organiserFirstName'] as String,
    campaignTitle: json['campaignTitle'] as String,
    participationRuleText: json['participationRuleText'] as String,
    rewardText: json['rewardText'] as String,
    inviteeRewardText: json['inviteeRewardText'] as String?,
    memberCount: GroupInvitePreview._read_memberCount(json['memberCount']),
    isFull: json['isFull'] as bool,
    expiresAt: GroupInvitePreview._read_expiresAt(json['expiresAt']),
    secondsRemaining: GroupInvitePreview._read_secondsRemaining(
      json['secondsRemaining'],
    ),
    additionalProperties:
        GroupInvitePreview._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupInvitePreview._readExtras(
            GroupInvitePreview._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupInvitePreviewToJson(
  GroupInvitePreview instance,
) => <String, dynamic>{
  'status': ?GroupInvitePreview._write_status(instance.status),
  'organiserFirstName': instance.organiserFirstName,
  'campaignTitle': instance.campaignTitle,
  'participationRuleText': instance.participationRuleText,
  'rewardText': instance.rewardText,
  'inviteeRewardText': instance.inviteeRewardText,
  'memberCount': ?GroupInvitePreview._write_memberCount(instance.memberCount),
  'isFull': instance.isFull,
  'expiresAt': ?GroupInvitePreview._write_expiresAt(instance.expiresAt),
  'secondsRemaining': ?GroupInvitePreview._write_secondsRemaining(
    instance.secondsRemaining,
  ),
};
