// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'paged_response_of_reward_ledger_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

PagedResponseOfRewardLedgerItem _$PagedResponseOfRewardLedgerItemFromJson(
  Map<String, dynamic> json,
) {
  $checkKeys(
    json,
    requiredKeys: const ['items', 'page', 'pageSize', 'totalCount'],
    disallowNullValues: const ['items', 'page', 'pageSize', 'totalCount'],
  );
  return PagedResponseOfRewardLedgerItem(
    items: (json['items'] as List<dynamic>)
        .map((e) => RewardLedgerItem.fromJson(e as Map<String, dynamic>))
        .toList(),
    page: PagedResponseOfRewardLedgerItem._read_page(json['page']),
    pageSize: PagedResponseOfRewardLedgerItem._read_pageSize(json['pageSize']),
    totalCount: PagedResponseOfRewardLedgerItem._read_totalCount(
      json['totalCount'],
    ),
    additionalProperties:
        PagedResponseOfRewardLedgerItem._extras(json, 'additionalProperties') ==
            null
        ? const {}
        : PagedResponseOfRewardLedgerItem._readExtras(
            PagedResponseOfRewardLedgerItem._extras(
              json,
              'additionalProperties',
            ),
          ),
  );
}

Map<String, dynamic> _$PagedResponseOfRewardLedgerItemToJson(
  PagedResponseOfRewardLedgerItem instance,
) => <String, dynamic>{
  'items': instance.items.map((e) => e.toJson()).toList(),
  'page': ?PagedResponseOfRewardLedgerItem._write_page(instance.page),
  'pageSize': ?PagedResponseOfRewardLedgerItem._write_pageSize(
    instance.pageSize,
  ),
  'totalCount': ?PagedResponseOfRewardLedgerItem._write_totalCount(
    instance.totalCount,
  ),
};
