// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'active_campaign_tier.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ActiveCampaignTier _$ActiveCampaignTierFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['qualifyingMembers', 'text'],
    disallowNullValues: const ['qualifyingMembers', 'text'],
  );
  return ActiveCampaignTier(
    qualifyingMembers: ActiveCampaignTier._read_qualifyingMembers(
      json['qualifyingMembers'],
    ),
    text: json['text'] as String,
    additionalProperties:
        ActiveCampaignTier._extras(json, 'additionalProperties') == null
        ? const {}
        : ActiveCampaignTier._readExtras(
            ActiveCampaignTier._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$ActiveCampaignTierToJson(ActiveCampaignTier instance) =>
    <String, dynamic>{
      'qualifyingMembers': ?ActiveCampaignTier._write_qualifyingMembers(
        instance.qualifyingMembers,
      ),
      'text': instance.text,
    };
