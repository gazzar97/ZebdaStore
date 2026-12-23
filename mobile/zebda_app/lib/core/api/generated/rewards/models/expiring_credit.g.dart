// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'expiring_credit.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

ExpiringCredit _$ExpiringCreditFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['amount', 'expiresAt'],
    disallowNullValues: const ['amount', 'expiresAt'],
  );
  return ExpiringCredit(
    amount: ExpiringCredit._read_amount(json['amount']),
    expiresAt: ExpiringCredit._read_expiresAt(json['expiresAt']),
    additionalProperties:
        ExpiringCredit._extras(json, 'additionalProperties') == null
        ? const {}
        : ExpiringCredit._readExtras(
            ExpiringCredit._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$ExpiringCreditToJson(ExpiringCredit instance) =>
    <String, dynamic>{
      'amount': ?ExpiringCredit._write_amount(instance.amount),
      'expiresAt': ?ExpiringCredit._write_expiresAt(instance.expiresAt),
    };
