// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'reward_ledger_item.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

RewardLedgerItem _$RewardLedgerItemFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'id',
      'type',
      'state',
      'amount',
      'label',
      'orderNumber',
      'expiresAt',
      'createdAt',
    ],
    disallowNullValues: const [
      'id',
      'type',
      'state',
      'amount',
      'label',
      'createdAt',
    ],
  );
  return RewardLedgerItem(
    id: json['id'] as String,
    type: RewardLedgerItem._read_type(json['type']),
    state: RewardLedgerItem._read_state(json['state']),
    amount: RewardLedgerItem._read_amount(json['amount']),
    label: json['label'] as String,
    orderNumber: json['orderNumber'] as String?,
    expiresAt: RewardLedgerItem._read_expiresAt(json['expiresAt']),
    createdAt: RewardLedgerItem._read_createdAt(json['createdAt']),
    additionalProperties:
        RewardLedgerItem._extras(json, 'additionalProperties') == null
        ? const {}
        : RewardLedgerItem._readExtras(
            RewardLedgerItem._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$RewardLedgerItemToJson(RewardLedgerItem instance) =>
    <String, dynamic>{
      'id': instance.id,
      'type': ?RewardLedgerItem._write_type(instance.type),
      'state': ?RewardLedgerItem._write_state(instance.state),
      'amount': ?RewardLedgerItem._write_amount(instance.amount),
      'label': instance.label,
      'orderNumber': instance.orderNumber,
      'expiresAt': RewardLedgerItem._write_expiresAt(instance.expiresAt),
      'createdAt': ?RewardLedgerItem._write_createdAt(instance.createdAt),
    };
