// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'product_card.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ProductCard _$ProductCardFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'name',
      'imageUrl',
      'fromPrice',
      'fromSalePrice',
      'hasMultipleVariants',
      'availability',
      'promotionBadges',
    ],
    disallowNullValues: const [
      'id',
      'name',
      'fromPrice',
      'hasMultipleVariants',
      'availability',
      'promotionBadges',
    ],
  );
  return ProductCard(
    id: json['id'] as String,
    name: json['name'] as String,
    imageUrl: json['imageUrl'] as String?,
    fromPrice: ProductCard._read_fromPrice(json['fromPrice']),
    fromSalePrice: ProductCard._read_fromSalePrice(json['fromSalePrice']),
    hasMultipleVariants: json['hasMultipleVariants'] as bool,
    availability: ProductCard._read_availability(json['availability']),
    promotionBadges: (json['promotionBadges'] as List<dynamic>)
        .map((e) => e as String)
        .toList(),
    additionalProperties:
        ProductCard._extras(json, 'additionalProperties') == null
        ? const {}
        : ProductCard._readExtras(
            ProductCard._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$ProductCardToJson(ProductCard instance) =>
    <String, dynamic>{
      'id': instance.id,
      'name': instance.name,
      'imageUrl': instance.imageUrl,
      'fromPrice': ?ProductCard._write_fromPrice(instance.fromPrice),
      'fromSalePrice': ProductCard._write_fromSalePrice(instance.fromSalePrice),
      'hasMultipleVariants': instance.hasMultipleVariants,
      'availability': ?ProductCard._write_availability(instance.availability),
      'promotionBadges': instance.promotionBadges,
    };
