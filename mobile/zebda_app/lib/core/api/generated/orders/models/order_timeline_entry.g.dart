// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'order_timeline_entry.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

OrderTimelineEntry _$OrderTimelineEntryFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['status', 'at'],
    disallowNullValues: const ['status', 'at'],
  );
  return OrderTimelineEntry(
    status: OrderTimelineEntry._read_status(json['status']),
    at: OrderTimelineEntry._read_at(json['at']),
    additionalProperties:
        OrderTimelineEntry._extras(json, 'additionalProperties') == null
        ? const {}
        : OrderTimelineEntry._readExtras(
            OrderTimelineEntry._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$OrderTimelineEntryToJson(OrderTimelineEntry instance) =>
    <String, dynamic>{
      'status': ?OrderTimelineEntry._write_status(instance.status),
      'at': ?OrderTimelineEntry._write_at(instance.at),
    };
