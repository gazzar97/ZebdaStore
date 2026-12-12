// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'product_variant_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ProductVariantResponse _$ProductVariantResponseFromJson(
  Map<String, dynamic> json,
) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'name',
      'price',
      'salePrice',
      'saleEndsAt',
      'availability',
      'maxPerOrder',
    ],
    disallowNullValues: const ['id', 'name', 'price', 'availability'],
  );
  return ProductVariantResponse(
    id: json['id'] as String,
    name: json['name'] as String,
    price: ProductVariantResponse._read_price(json['price']),
    salePrice: ProductVariantResponse._read_salePrice(json['salePrice']),
    saleEndsAt: ProductVariantResponse._read_saleEndsAt(json['saleEndsAt']),
    availability: ProductVariantResponse._read_availability(
      json['availability'],
    ),
    maxPerOrder: ProductVariantResponse._read_maxPerOrder(json['maxPerOrder']),
    additionalProperties:
        ProductVariantResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : ProductVariantResponse._readExtras(
            ProductVariantResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$ProductVariantResponseToJson(
  ProductVariantResponse instance,
) => <String, dynamic>{
  'id': instance.id,
  'name': instance.name,
  'price': ?ProductVariantResponse._write_price(instance.price),
  'salePrice': ProductVariantResponse._write_salePrice(instance.salePrice),
  'saleEndsAt': ProductVariantResponse._write_saleEndsAt(instance.saleEndsAt),
  'availability': ?ProductVariantResponse._write_availability(
    instance.availability,
  ),
  'maxPerOrder': ProductVariantResponse._write_maxPerOrder(
    instance.maxPerOrder,
  ),
};
