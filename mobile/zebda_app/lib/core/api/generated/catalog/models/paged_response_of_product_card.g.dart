// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'paged_response_of_product_card.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PagedResponseOfProductCard _$PagedResponseOfProductCardFromJson(
  Map<String, dynamic> json,
) {
  $checkKeys(
    json,
    requiredKeys: const ['items', 'page', 'pageSize', 'totalCount'],
    disallowNullValues: const ['items', 'page', 'pageSize', 'totalCount'],
  );
  return PagedResponseOfProductCard(
    items: (json['items'] as List<dynamic>)
        .map((e) => ProductCard.fromJson(e as Map<String, dynamic>))
        .toList(),
    page: PagedResponseOfProductCard._read_page(json['page']),
    pageSize: PagedResponseOfProductCard._read_pageSize(json['pageSize']),
    totalCount: PagedResponseOfProductCard._read_totalCount(json['totalCount']),
    additionalProperties:
        PagedResponseOfProductCard._extras(json, 'additionalProperties') == null
        ? const {}
        : PagedResponseOfProductCard._readExtras(
            PagedResponseOfProductCard._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$PagedResponseOfProductCardToJson(
  PagedResponseOfProductCard instance,
) => <String, dynamic>{
  'items': instance.items.map((e) => e.toJson()).toList(),
  'page': ?PagedResponseOfProductCard._write_page(instance.page),
  'pageSize': ?PagedResponseOfProductCard._write_pageSize(instance.pageSize),
  'totalCount': ?PagedResponseOfProductCard._write_totalCount(
    instance.totalCount,
  ),
};
