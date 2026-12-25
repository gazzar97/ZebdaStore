// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'paged_response_of_group_order_summary.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PagedResponseOfGroupOrderSummary _$PagedResponseOfGroupOrderSummaryFromJson(
  Map<String, dynamic> json,
) {
  $checkKeys(
    json,
    requiredKeys: const ['items', 'page', 'pageSize', 'totalCount'],
    disallowNullValues: const ['items', 'page', 'pageSize', 'totalCount'],
  );
  return PagedResponseOfGroupOrderSummary(
    items: (json['items'] as List<dynamic>)
        .map((e) => GroupOrderSummary.fromJson(e as Map<String, dynamic>))
        .toList(),
    page: PagedResponseOfGroupOrderSummary._read_page(json['page']),
    pageSize: PagedResponseOfGroupOrderSummary._read_pageSize(json['pageSize']),
    totalCount: PagedResponseOfGroupOrderSummary._read_totalCount(
      json['totalCount'],
    ),
    additionalProperties:
        PagedResponseOfGroupOrderSummary._extras(
              json,
              'additionalProperties',
            ) ==
            null
        ? const {}
        : PagedResponseOfGroupOrderSummary._readExtras(
            PagedResponseOfGroupOrderSummary._extras(
              json,
              'additionalProperties',
            ),
          ),
  );
}

Map<String, dynamic> _$PagedResponseOfGroupOrderSummaryToJson(
  PagedResponseOfGroupOrderSummary instance,
) => <String, dynamic>{
  'items': instance.items.map((e) => e.toJson()).toList(),
  'page': ?PagedResponseOfGroupOrderSummary._write_page(instance.page),
  'pageSize': ?PagedResponseOfGroupOrderSummary._write_pageSize(
    instance.pageSize,
  ),
  'totalCount': ?PagedResponseOfGroupOrderSummary._write_totalCount(
    instance.totalCount,
  ),
};
