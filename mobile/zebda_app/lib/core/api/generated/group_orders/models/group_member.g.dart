// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_member.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupMember _$GroupMemberFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'memberId',
      'firstName',
      'role',
      'itemCount',
      'joinedVia',
      'subtotal',
      'qualification',
      'items',
    ],
    disallowNullValues: const ['memberId', 'firstName', 'role', 'itemCount'],
  );
  return GroupMember(
    memberId: json['memberId'] as String,
    firstName: json['firstName'] as String,
    role: GroupMember._read_role(json['role']),
    itemCount: GroupMember._read_itemCount(json['itemCount']),
    joinedVia: GroupMember._read_joinedVia(json['joinedVia']),
    subtotal: GroupMember._read_subtotal(json['subtotal']),
    qualification: json['qualification'] == null
        ? null
        : GroupMemberQualification.fromJson(
            json['qualification'] as Map<String, dynamic>,
          ),
    items: (json['items'] as List<dynamic>?)
        ?.map((e) => QuoteLine.fromJson(e as Map<String, dynamic>))
        .toList(),
    additionalProperties:
        GroupMember._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupMember._readExtras(
            GroupMember._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupMemberToJson(GroupMember instance) =>
    <String, dynamic>{
      'memberId': instance.memberId,
      'firstName': instance.firstName,
      'role': ?GroupMember._write_role(instance.role),
      'itemCount': ?GroupMember._write_itemCount(instance.itemCount),
      'joinedVia': GroupMember._write_joinedVia(instance.joinedVia),
      'subtotal': GroupMember._write_subtotal(instance.subtotal),
      'qualification': instance.qualification?.toJson(),
      'items': instance.items?.map((e) => e.toJson()).toList(),
    };
