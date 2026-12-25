// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'set_group_item_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SetGroupItemRequest _$SetGroupItemRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['quantity'],
    disallowNullValues: const ['quantity'],
  );
  return SetGroupItemRequest(
    quantity: SetGroupItemRequest._read_quantity(json['quantity']),
    additionalProperties:
        SetGroupItemRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : SetGroupItemRequest._readExtras(
            SetGroupItemRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$SetGroupItemRequestToJson(
  SetGroupItemRequest instance,
) => <String, dynamic>{
  'quantity': ?SetGroupItemRequest._write_quantity(instance.quantity),
};
