// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'quote_discount.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

QuoteDiscount _$QuoteDiscountFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['source', 'sourceId', 'label', 'amount'],
    disallowNullValues: const ['source', 'label', 'amount'],
  );
  return QuoteDiscount(
    source: QuoteDiscount._read_source(json['source']),
    sourceId: json['sourceId'] as String?,
    label: json['label'] as String,
    amount: QuoteDiscount._read_amount(json['amount']),
    additionalProperties:
        QuoteDiscount._extras(json, 'additionalProperties') == null
        ? const {}
        : QuoteDiscount._readExtras(
            QuoteDiscount._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$QuoteDiscountToJson(QuoteDiscount instance) =>
    <String, dynamic>{
      'source': ?QuoteDiscount._write_source(instance.source),
      'sourceId': instance.sourceId,
      'label': instance.label,
      'amount': ?QuoteDiscount._write_amount(instance.amount),
    };
