// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'quote_line.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

QuoteLine _$QuoteLineFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const [
      'variantId',
      'productId',
      'productName',
      'variantName',
      'imageUrl',
      'quantity',
      'unitPrice',
      'unitSalePrice',
      'lineSubtotal',
      'availability',
      'maxPerOrder',
      'issue',
    ],
    disallowNullValues: const [
      'variantId',
      'productId',
      'productName',
      'variantName',
      'quantity',
      'unitPrice',
      'lineSubtotal',
      'availability',
    ],
  );
  return QuoteLine(
    variantId: json['variantId'] as String,
    productId: json['productId'] as String,
    productName: json['productName'] as String,
    variantName: json['variantName'] as String,
    imageUrl: json['imageUrl'] as String?,
    quantity: QuoteLine._read_quantity(json['quantity']),
    unitPrice: QuoteLine._read_unitPrice(json['unitPrice']),
    unitSalePrice: QuoteLine._read_unitSalePrice(json['unitSalePrice']),
    lineSubtotal: QuoteLine._read_lineSubtotal(json['lineSubtotal']),
    availability: QuoteLine._read_availability(json['availability']),
    maxPerOrder: QuoteLine._read_maxPerOrder(json['maxPerOrder']),
    issue: json['issue'] == null
        ? null
        : QuoteLineIssue.fromJson(json['issue'] as Map<String, dynamic>),
    additionalProperties:
        QuoteLine._extras(json, 'additionalProperties') == null
        ? const {}
        : QuoteLine._readExtras(
            QuoteLine._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$QuoteLineToJson(QuoteLine instance) => <String, dynamic>{
  'variantId': instance.variantId,
  'productId': instance.productId,
  'productName': instance.productName,
  'variantName': instance.variantName,
  'imageUrl': instance.imageUrl,
  'quantity': ?QuoteLine._write_quantity(instance.quantity),
  'unitPrice': ?QuoteLine._write_unitPrice(instance.unitPrice),
  'unitSalePrice': QuoteLine._write_unitSalePrice(instance.unitSalePrice),
  'lineSubtotal': ?QuoteLine._write_lineSubtotal(instance.lineSubtotal),
  'availability': ?QuoteLine._write_availability(instance.availability),
  'maxPerOrder': QuoteLine._write_maxPerOrder(instance.maxPerOrder),
  'issue': instance.issue?.toJson(),
};
