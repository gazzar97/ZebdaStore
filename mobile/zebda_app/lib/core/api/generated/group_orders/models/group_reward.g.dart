// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_reward.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupReward _$GroupRewardFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['qualifyingMembers', 'currentTier', 'nextTier'],
    disallowNullValues: const ['qualifyingMembers'],
  );
  return GroupReward(
    qualifyingMembers: GroupReward._read_qualifyingMembers(
      json['qualifyingMembers'],
    ),
    currentTier: json['currentTier'] == null
        ? null
        : GroupCurrentTier.fromJson(
            json['currentTier'] as Map<String, dynamic>,
          ),
    nextTier: json['nextTier'] == null
        ? null
        : GroupNextTier.fromJson(json['nextTier'] as Map<String, dynamic>),
    additionalProperties:
        GroupReward._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupReward._readExtras(
            GroupReward._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupRewardToJson(GroupReward instance) =>
    <String, dynamic>{
      'qualifyingMembers': ?GroupReward._write_qualifyingMembers(
        instance.qualifyingMembers,
      ),
      'currentTier': instance.currentTier?.toJson(),
      'nextTier': instance.nextTier?.toJson(),
    };
