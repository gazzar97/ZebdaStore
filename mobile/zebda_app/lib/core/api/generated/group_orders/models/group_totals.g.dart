// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'group_totals.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

GroupTotals _$GroupTotalsFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['subtotal', 'estimatedTotal'],
    disallowNullValues: const ['subtotal', 'estimatedTotal'],
  );
  return GroupTotals(
    subtotal: GroupTotals._read_subtotal(json['subtotal']),
    estimatedTotal: GroupTotals._read_estimatedTotal(json['estimatedTotal']),
    additionalProperties:
        GroupTotals._extras(json, 'additionalProperties') == null
        ? const {}
        : GroupTotals._readExtras(
            GroupTotals._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$GroupTotalsToJson(
  GroupTotals instance,
) => <String, dynamic>{
  'subtotal': ?GroupTotals._write_subtotal(instance.subtotal),
  'estimatedTotal': ?GroupTotals._write_estimatedTotal(instance.estimatedTotal),
};
