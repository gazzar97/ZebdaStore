// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'set_cart_item_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

SetCartItemRequest _$SetCartItemRequestFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['quantity'],
    disallowNullValues: const ['quantity'],
  );
  return SetCartItemRequest(
    quantity: SetCartItemRequest._read_quantity(json['quantity']),
    additionalProperties:
        SetCartItemRequest._extras(json, 'additionalProperties') == null
        ? const {}
        : SetCartItemRequest._readExtras(
            SetCartItemRequest._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$SetCartItemRequestToJson(SetCartItemRequest instance) =>
    <String, dynamic>{
      'quantity': ?SetCartItemRequest._write_quantity(instance.quantity),
    };
