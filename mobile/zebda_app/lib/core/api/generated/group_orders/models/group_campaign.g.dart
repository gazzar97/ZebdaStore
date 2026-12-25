// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_campaign.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupCampaign _$GroupCampaignFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'title',
      'participationRuleText',
      'rewardText',
      'inviteeRewardText',
    ],
    disallowNullValues: const [
      'id',
      'title',
      'participationRuleText',
      'rewardText',
    ],
  );
  return GroupCampaign(
    id: json['id'] as String,
    title: json['title'] as String,
    participationRuleText: json['participationRuleText'] as String,
    rewardText: json['rewardText'] as String,
    inviteeRewardText: json['inviteeRewardText'] as String?,
    additionalProperties:
        GroupCampaign._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupCampaign._readExtras(
            GroupCampaign._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupCampaignToJson(GroupCampaign instance) =>
    <String, dynamic>{
      'id': instance.id,
      'title': instance.title,
      'participationRuleText': instance.participationRuleText,
      'rewardText': instance.rewardText,
      'inviteeRewardText': instance.inviteeRewardText,
    };
