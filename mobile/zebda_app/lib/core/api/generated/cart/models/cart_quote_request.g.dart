// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'cart_quote_request.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

CartQuoteRequest _$CartQuoteRequestFromJson(Map<String, dynamic> json) =>
    CartQuoteRequest(
      promoCode: json['promoCode'] as String?,
      useCredit: json['useCredit'] as bool?,
      additionalProperties:
          CartQuoteRequest._extras(json, 'additionalProperties') == null
          ? const {}
          : CartQuoteRequest._readExtras(
              CartQuoteRequest._extras(json, 'additionalProperties'),
            ),
    );

Map<String, dynamic> _$CartQuoteRequestToJson(CartQuoteRequest instance) =>
    <String, dynamic>{
      'promoCode': ?instance.promoCode,
      'useCredit': ?instance.useCredit,
    };
