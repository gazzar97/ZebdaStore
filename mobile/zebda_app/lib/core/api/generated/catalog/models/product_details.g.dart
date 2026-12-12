// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'product_details.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ProductDetails _$ProductDetailsFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'name',
      'description',
      'categoryId',
      'categoryName',
      'images',
      'variants',
      'promotionBadges',
    ],
    disallowNullValues: const [
      'id',
      'name',
      'categoryId',
      'categoryName',
      'images',
      'variants',
      'promotionBadges',
    ],
  );
  return ProductDetails(
    id: json['id'] as String,
    name: json['name'] as String,
    description: json['description'] as String?,
    categoryId: json['categoryId'] as String,
    categoryName: json['categoryName'] as String,
    images: (json['images'] as List<dynamic>)
        .map((e) => ImageUrls.fromJson(e as Map<String, dynamic>))
        .toList(),
    variants: (json['variants'] as List<dynamic>)
        .map((e) => ProductVariantResponse.fromJson(e as Map<String, dynamic>))
        .toList(),
    promotionBadges: (json['promotionBadges'] as List<dynamic>)
        .map((e) => e as String)
        .toList(),
    additionalProperties:
        ProductDetails._extras(json, 'additionalProperties') == null
        ? const {}
        : ProductDetails._readExtras(
            ProductDetails._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$ProductDetailsToJson(ProductDetails instance) =>
    <String, dynamic>{
      'id': instance.id,
      'name': instance.name,
      'description': instance.description,
      'categoryId': instance.categoryId,
      'categoryName': instance.categoryName,
      'images': instance.images.map((e) => e.toJson()).toList(),
      'variants': instance.variants.map((e) => e.toJson()).toList(),
      'promotionBadges': instance.promotionBadges,
    };
