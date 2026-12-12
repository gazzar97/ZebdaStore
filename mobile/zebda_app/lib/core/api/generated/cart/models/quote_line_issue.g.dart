// GENERATED CODE - DO NOT MODIFY BY HAND

part of 'quote_line_issue.dart';

// **************************************************************************
// JsonSerializableGenerator
// **************************************************************************

QuoteLineIssue _$QuoteLineIssueFromJson(Map<String, dynamic> json) {
  $checkKeys(
    json,
    requiredKeys: const ['code', 'message'],
    disallowNullValues: const ['code', 'message'],
  );
  return QuoteLineIssue(
    code: json['code'] as String,
    message: json['message'] as String,
    additionalProperties:
        QuoteLineIssue._extras(json, 'additionalProperties') == null
        ? const {}
        : QuoteLineIssue._readExtras(
            QuoteLineIssue._extras(json, 'additionalProperties'),
          ),
  );
}

Map<String, dynamic> _$QuoteLineIssueToJson(QuoteLineIssue instance) =>
    <String, dynamic>{'code': instance.code, 'message': instance.message};
