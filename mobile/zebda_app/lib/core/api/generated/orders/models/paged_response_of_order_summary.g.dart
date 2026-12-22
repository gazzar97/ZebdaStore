// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'paged_response_of_order_summary.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PagedResponseOfOrderSummary _$PagedResponseOfOrderSummaryFromJson(
  Map<String, dynamic> json,
) {
  $checkKeys(
    json,
    requiredKeys: const ['items', 'page', 'pageSize', 'totalCount'],
    disallowNullValues: const ['items', 'page', 'pageSize', 'totalCount'],
  );
  return PagedResponseOfOrderSummary(
    items: (json['items'] as List<dynamic>)
        .map((e) => OrderSummary.fromJson(e as Map<String, dynamic>))
        .toList(),
    page: PagedResponseOfOrderSummary._read_page(json['page']),
    pageSize: PagedResponseOfOrderSummary._read_pageSize(json['pageSize']),
    totalCount: PagedResponseOfOrderSummary._read_totalCount(
      json['totalCount'],
    ),
    additionalProperties:
        PagedResponseOfOrderSummary._extras(json, 'additionalProperties') ==
            null
        ? const {}
        : PagedResponseOfOrderSummary._readExtras(
            PagedResponseOfOrderSummary._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$PagedResponseOfOrderSummaryToJson(
  PagedResponseOfOrderSummary instance,
) => <String, dynamic>{
  'items': instance.items.map((e) => e.toJson()).toList(),
  'page': ?PagedResponseOfOrderSummary._write_page(instance.page),
  'pageSize': ?PagedResponseOfOrderSummary._write_pageSize(instance.pageSize),
  'totalCount': ?PagedResponseOfOrderSummary._write_totalCount(
    instance.totalCount,
  ),
};
