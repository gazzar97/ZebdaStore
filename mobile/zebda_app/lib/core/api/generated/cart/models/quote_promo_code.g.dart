// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'quote_promo_code.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

QuotePromoCode _$QuotePromoCodeFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['code', 'status', 'message'],
    disallowNullValues: const ['code', 'status', 'message'],
  );
  return QuotePromoCode(
    code: json['code'] as String,
    status: QuotePromoCode._read_status(json['status']),
    message: json['message'] as String,
    additionalProperties:
        QuotePromoCode._extras(json, 'additionalProperties') == null
        ? const {}
        : QuotePromoCode._readExtras(
            QuotePromoCode._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$QuotePromoCodeToJson(QuotePromoCode instance) =>
    <String, dynamic>{
      'code': instance.code,
      'status': ?QuotePromoCode._write_status(instance.status),
      'message': instance.message,
    };
