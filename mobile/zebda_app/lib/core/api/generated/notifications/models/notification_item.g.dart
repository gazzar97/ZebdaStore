// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'notification_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NotificationItem _$NotificationItemFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'type',
      'title',
      'body',
      'deepLink',
      'isRead',
      'createdAt',
    ],
    disallowNullValues: const [
      'id',
      'type',
      'title',
      'body',
      'deepLink',
      'isRead',
      'createdAt',
    ],
  );
  return NotificationItem(
    id: json['id'] as String,
    type: NotificationItem._read_type(json['type']),
    title: json['title'] as String,
    body: json['body'] as String,
    deepLink: json['deepLink'] as String,
    isRead: json['isRead'] as bool,
    createdAt: NotificationItem._read_createdAt(json['createdAt']),
    additionalProperties:
        NotificationItem._extras(json, 'additionalProperties') == null
        ? const {}
        : NotificationItem._readExtras(
            NotificationItem._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$NotificationItemToJson(NotificationItem instance) =>
    <String, dynamic>{
      'id': instance.id,
      'type': ?NotificationItem._write_type(instance.type),
      'title': instance.title,
      'body': instance.body,
      'deepLink': instance.deepLink,
      'isRead': instance.isRead,
      'createdAt': ?NotificationItem._write_createdAt(instance.createdAt),
    };
