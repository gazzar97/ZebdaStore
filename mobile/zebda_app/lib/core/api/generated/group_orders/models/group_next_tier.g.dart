// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_next_tier.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupNextTier _$GroupNextTierFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['qualifyingMembers', 'text', 'membersNeeded'],
    disallowNullValues: const ['qualifyingMembers', 'text', 'membersNeeded'],
  );
  return GroupNextTier(
    qualifyingMembers: GroupNextTier._read_qualifyingMembers(
      json['qualifyingMembers'],
    ),
    text: json['text'] as String,
    membersNeeded: GroupNextTier._read_membersNeeded(json['membersNeeded']),
    additionalProperties:
        GroupNextTier._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupNextTier._readExtras(
            GroupNextTier._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupNextTierToJson(
  GroupNextTier instance,
) => <String, dynamic>{
  'qualifyingMembers': ?GroupNextTier._write_qualifyingMembers(
    instance.qualifyingMembers,
  ),
  'text': instance.text,
  'membersNeeded': ?GroupNextTier._write_membersNeeded(instance.membersNeeded),
};
