// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'mark_notifications_read_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

MarkNotificationsReadRequest _$MarkNotificationsReadRequestFromJson(
  Map<String, dynamic> json,
) => MarkNotificationsReadRequest(
  ids: (json['ids'] as List<dynamic>?)?.map((e) => e as String).toList(),
  all: json['all'] as bool?,
  additionalProperties:
      MarkNotificationsReadRequest._extras(json, 'additionalProperties') == null
      ? const {}
      : MarkNotificationsReadRequest._readExtras(
          MarkNotificationsReadRequest._extras(json, 'additionalProperties'),
        ),
);

Map<String, dynamic> _$MarkNotificationsReadRequestToJson(
  MarkNotificationsReadRequest instance,
) => <String, dynamic>{'ids': ?instance.ids, 'all': ?instance.all};
