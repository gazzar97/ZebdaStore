// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'notifications_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

NotificationsResponse _$NotificationsResponseFromJson(
  Map<String, dynamic> json,
) {
  $checkKeys(
    json,
    requiredKeys: const ['items', 'unreadCount'],
    disallowNullValues: const ['items', 'unreadCount'],
  );
  return NotificationsResponse(
    items: (json['items'] as List<dynamic>)
        .map((e) => NotificationItem.fromJson(e as Map<String, dynamic>))
        .toList(),
    unreadCount: NotificationsResponse._read_unreadCount(json['unreadCount']),
    additionalProperties:
        NotificationsResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : NotificationsResponse._readExtras(
            NotificationsResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$NotificationsResponseToJson(
  NotificationsResponse instance,
) => <String, dynamic>{
  'items': instance.items.map((e) => e.toJson()).toList(),
  'unreadCount': ?NotificationsResponse._write_unreadCount(
    instance.unreadCount,
  ),
};
