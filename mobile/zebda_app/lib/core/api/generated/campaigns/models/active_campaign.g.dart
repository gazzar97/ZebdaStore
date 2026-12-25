// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'active_campaign.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ActiveCampaign _$ActiveCampaignFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'title',
      'description',
      'bannerUrl',
      'participationRuleText',
      'tiers',
      'inviteeRewardText',
      'joinWindowMinutes',
      'maxMembers',
      'endsAt',
    ],
    disallowNullValues: const [
      'id',
      'title',
      'description',
      'participationRuleText',
      'tiers',
      'joinWindowMinutes',
      'maxMembers',
      'endsAt',
    ],
  );
  return ActiveCampaign(
    id: json['id'] as String,
    title: json['title'] as String,
    description: json['description'] as String,
    bannerUrl: json['bannerUrl'] as String?,
    participationRuleText: json['participationRuleText'] as String,
    tiers: (json['tiers'] as List<dynamic>)
        .map((e) => ActiveCampaignTier.fromJson(e as Map<String, dynamic>))
        .toList(),
    inviteeRewardText: json['inviteeRewardText'] as String?,
    joinWindowMinutes: ActiveCampaign._read_joinWindowMinutes(
      json['joinWindowMinutes'],
    ),
    maxMembers: ActiveCampaign._read_maxMembers(json['maxMembers']),
    endsAt: ActiveCampaign._read_endsAt(json['endsAt']),
    additionalProperties:
        ActiveCampaign._extras(json, 'additionalProperties') == null
        ? const {}
        : ActiveCampaign._readExtras(
            ActiveCampaign._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$ActiveCampaignToJson(ActiveCampaign instance) =>
    <String, dynamic>{
      'id': instance.id,
      'title': instance.title,
      'description': instance.description,
      'bannerUrl': instance.bannerUrl,
      'participationRuleText': instance.participationRuleText,
      'tiers': instance.tiers.map((e) => e.toJson()).toList(),
      'inviteeRewardText': instance.inviteeRewardText,
      'joinWindowMinutes': ?ActiveCampaign._write_joinWindowMinutes(
        instance.joinWindowMinutes,
      ),
      'maxMembers': ?ActiveCampaign._write_maxMembers(instance.maxMembers),
      'endsAt': ?ActiveCampaign._write_endsAt(instance.endsAt),
    };
