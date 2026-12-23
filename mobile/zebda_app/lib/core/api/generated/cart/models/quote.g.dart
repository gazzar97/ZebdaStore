// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'quote.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

Quote _$QuoteFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'lines',
      'subtotal',
      'discounts',
      'discountTotal',
      'creditApplied',
      'creditAvailable',
      'deliveryFee',
      'freeDeliveryThreshold',
      'freeDeliveryRemaining',
      'total',
      'minimumOrder',
      'meetsMinimumOrder',
      'canCheckout',
      'promoCode',
    ],
    disallowNullValues: const [
      'lines',
      'subtotal',
      'discounts',
      'discountTotal',
      'creditApplied',
      'creditAvailable',
      'deliveryFee',
      'freeDeliveryThreshold',
      'freeDeliveryRemaining',
      'total',
      'minimumOrder',
      'meetsMinimumOrder',
      'canCheckout',
    ],
  );
  return Quote(
    lines: (json['lines'] as List<dynamic>)
        .map((e) => QuoteLine.fromJson(e as Map<String, dynamic>))
        .toList(),
    subtotal: Quote._read_subtotal(json['subtotal']),
    discounts: (json['discounts'] as List<dynamic>)
        .map((e) => QuoteDiscount.fromJson(e as Map<String, dynamic>))
        .toList(),
    discountTotal: Quote._read_discountTotal(json['discountTotal']),
    creditApplied: Quote._read_creditApplied(json['creditApplied']),
    creditAvailable: Quote._read_creditAvailable(json['creditAvailable']),
    deliveryFee: Quote._read_deliveryFee(json['deliveryFee']),
    freeDeliveryThreshold: Quote._read_freeDeliveryThreshold(
      json['freeDeliveryThreshold'],
    ),
    freeDeliveryRemaining: Quote._read_freeDeliveryRemaining(
      json['freeDeliveryRemaining'],
    ),
    total: Quote._read_total(json['total']),
    minimumOrder: Quote._read_minimumOrder(json['minimumOrder']),
    meetsMinimumOrder: json['meetsMinimumOrder'] as bool,
    canCheckout: json['canCheckout'] as bool,
    promoCode: json['promoCode'] == null
        ? null
        : QuotePromoCode.fromJson(json['promoCode'] as Map<String, dynamic>),
    additionalProperties: Quote._extras(json, 'additionalProperties') == null
        ? const {}
        : Quote._readExtras(Quote._extras(json, 'additionalProperties')),
  );
}

Map<String, dynamic> _$QuoteToJson(Quote instance) => <String, dynamic>{
  'lines': instance.lines.map((e) => e.toJson()).toList(),
  'subtotal': ?Quote._write_subtotal(instance.subtotal),
  'discounts': instance.discounts.map((e) => e.toJson()).toList(),
  'discountTotal': ?Quote._write_discountTotal(instance.discountTotal),
  'creditApplied': ?Quote._write_creditApplied(instance.creditApplied),
  'creditAvailable': ?Quote._write_creditAvailable(instance.creditAvailable),
  'deliveryFee': ?Quote._write_deliveryFee(instance.deliveryFee),
  'freeDeliveryThreshold': ?Quote._write_freeDeliveryThreshold(
    instance.freeDeliveryThreshold,
  ),
  'freeDeliveryRemaining': ?Quote._write_freeDeliveryRemaining(
    instance.freeDeliveryRemaining,
  ),
  'total': ?Quote._write_total(instance.total),
  'minimumOrder': ?Quote._write_minimumOrder(instance.minimumOrder),
  'meetsMinimumOrder': instance.meetsMinimumOrder,
  'canCheckout': instance.canCheckout,
  'promoCode': instance.promoCode?.toJson(),
};
