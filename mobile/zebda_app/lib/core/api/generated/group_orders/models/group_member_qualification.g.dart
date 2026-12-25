// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_member_qualification.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupMemberQualification _$GroupMemberQualificationFromJson(
  Map<String, dynamic> json,
) {
  $checkKeys(
    json,
    requiredKeys: const ['status', 'reasonText'],
    disallowNullValues: const ['status'],
  );
  return GroupMemberQualification(
    status: GroupMemberQualification._read_status(json['status']),
    reasonText: json['reasonText'] as String?,
    additionalProperties:
        GroupMemberQualification._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupMemberQualification._readExtras(
            GroupMemberQualification._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupMemberQualificationToJson(
  GroupMemberQualification instance,
) => <String, dynamic>{
  'status': ?GroupMemberQualification._write_status(instance.status),
  'reasonText': instance.reasonText,
};
