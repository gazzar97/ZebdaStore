// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_organiser.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupOrganiser _$GroupOrganiserFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['firstName'],
    disallowNullValues: const ['firstName'],
  );
  return GroupOrganiser(
    firstName: json['firstName'] as String,
    additionalProperties:
        GroupOrganiser._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupOrganiser._readExtras(
            GroupOrganiser._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupOrganiserToJson(GroupOrganiser instance) =>
    <String, dynamic>{'firstName': instance.firstName};
