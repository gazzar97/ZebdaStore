// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'order_item_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

OrderItemResponse _$OrderItemResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'variantId',
      'productId',
      'productName',
      'variantName',
      'imageUrl',
      'quantity',
      'unitPrice',
      'unitSalePrice',
      'lineSubtotal',
    ],
    disallowNullValues: const [
      'variantId',
      'productId',
      'productName',
      'variantName',
      'quantity',
      'unitPrice',
      'lineSubtotal',
    ],
  );
  return OrderItemResponse(
    variantId: json['variantId'] as String,
    productId: json['productId'] as String,
    productName: json['productName'] as String,
    variantName: json['variantName'] as String,
    imageUrl: json['imageUrl'] as String?,
    quantity: OrderItemResponse._read_quantity(json['quantity']),
    unitPrice: OrderItemResponse._read_unitPrice(json['unitPrice']),
    unitSalePrice: OrderItemResponse._read_unitSalePrice(json['unitSalePrice']),
    lineSubtotal: OrderItemResponse._read_lineSubtotal(json['lineSubtotal']),
    additionalProperties:
        OrderItemResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : OrderItemResponse._readExtras(
            OrderItemResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$OrderItemResponseToJson(
  OrderItemResponse instance,
) => <String, dynamic>{
  'variantId': instance.variantId,
  'productId': instance.productId,
  'productName': instance.productName,
  'variantName': instance.variantName,
  'imageUrl': instance.imageUrl,
  'quantity': ?OrderItemResponse._write_quantity(instance.quantity),
  'unitPrice': ?OrderItemResponse._write_unitPrice(instance.unitPrice),
  'unitSalePrice': OrderItemResponse._write_unitSalePrice(
    instance.unitSalePrice,
  ),
  'lineSubtotal': ?OrderItemResponse._write_lineSubtotal(instance.lineSubtotal),
};
