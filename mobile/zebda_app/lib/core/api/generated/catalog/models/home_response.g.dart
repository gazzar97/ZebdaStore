// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'home_response.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

HomeResponse _$HomeResponseFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['categories', 'onSale', 'newest', 'campaigns'],
    disallowNullValues: const ['categories', 'onSale', 'newest', 'campaigns'],
  );
  return HomeResponse(
    categories: (json['categories'] as List<dynamic>)
        .map((e) => CategoryResponse.fromJson(e as Map<String, dynamic>))
        .toList(),
    onSale: (json['onSale'] as List<dynamic>)
        .map((e) => ProductCard.fromJson(e as Map<String, dynamic>))
        .toList(),
    newest: (json['newest'] as List<dynamic>)
        .map((e) => ProductCard.fromJson(e as Map<String, dynamic>))
        .toList(),
    campaigns: (json['campaigns'] as List<dynamic>)
        .map((e) => ActiveCampaign.fromJson(e as Map<String, dynamic>))
        .toList(),
    additionalProperties:
        HomeResponse._extras(json, 'additionalProperties') == null
        ? const {}
        : HomeResponse._readExtras(
            HomeResponse._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$HomeResponseToJson(HomeResponse instance) =>
    <String, dynamic>{
      'categories': instance.categories.map((e) => e.toJson()).toList(),
      'onSale': instance.onSale.map((e) => e.toJson()).toList(),
      'newest': instance.newest.map((e) => e.toJson()).toList(),
      'campaigns': instance.campaigns.map((e) => e.toJson()).toList(),
    };
