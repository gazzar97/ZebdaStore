// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_current_tier.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupCurrentTier _$GroupCurrentTierFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'qualifyingMembers',
      'text',
      'estimatedAmount',
      'kind',
      'noteText',
    ],
    disallowNullValues: const [
      'qualifyingMembers',
      'text',
      'estimatedAmount',
      'kind',
    ],
  );
  return GroupCurrentTier(
    qualifyingMembers: GroupCurrentTier._read_qualifyingMembers(
      json['qualifyingMembers'],
    ),
    text: json['text'] as String,
    estimatedAmount: GroupCurrentTier._read_estimatedAmount(
      json['estimatedAmount'],
    ),
    kind: GroupCurrentTier._read_kind(json['kind']),
    noteText: json['noteText'] as String?,
    additionalProperties:
        GroupCurrentTier._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupCurrentTier._readExtras(
            GroupCurrentTier._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupCurrentTierToJson(GroupCurrentTier instance) =>
    <String, dynamic>{
      'qualifyingMembers': ?GroupCurrentTier._write_qualifyingMembers(
        instance.qualifyingMembers,
      ),
      'text': instance.text,
      'estimatedAmount': ?GroupCurrentTier._write_estimatedAmount(
        instance.estimatedAmount,
      ),
      'kind': ?GroupCurrentTier._write_kind(instance.kind),
      'noteText': instance.noteText,
    };
