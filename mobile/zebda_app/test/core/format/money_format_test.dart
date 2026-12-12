import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/format/money_format.dart';
import 'package:zebda_app/l10n/gen/app_localizations_ar.dart';

/// P2 AC 4 and P3 AC 3 (docs/13 §10).
void main() {
  final l10n = AppLocalizationsAr();

  const cases = {
    4500: '45.00 ج.م',
    125000: '1,250.00 ج.م',
    5: '0.05 ج.م',
    0: '0.00 ج.م',
    -500: '\u2066-5.00\u2069 ج.م',
    12550: '125.50 ج.م',
    99: '0.99 ج.م',
    100: '1.00 ج.م',
    99999: '999.99 ج.م',
    100000: '1,000.00 ج.م',
    123456789: '1,234,567.89 ج.م',
    10000000000: '100,000,000.00 ج.م',
    -125000: '\u2066-1,250.00\u2069 ج.م',
    -5: '\u2066-0.05\u2069 ج.م',
  };

  for (final MapEntry(key: piastres, value: expected) in cases.entries) {
    test('$piastres -> $expected', () {
      expect(formatMoney(piastres, l10n), expected);
    });
  }

  test('formatAmount has no currency', () {
    expect(formatAmount(125000), '1,250.00');
  });

  test('negative amounts: the signed number is an LRI … PDI island', () {
    expect(formatMoney(-500, l10n), '\u2066-5.00\u2069 ج.م');
    expect(formatMoney(-125000, l10n), '\u2066-1,250.00\u2069 ج.م');
    expect(formatAmount(-500), '\u2066-5.00\u2069');
    expect(formatAmount(-500).codeUnits.first, 0x2066);
    expect(formatAmount(-500).codeUnits.last, 0x2069);
  });

  test('positive amounts and zero carry no isolate marks', () {
    for (final amount in [0, 5, 4500, 125000]) {
      expect(formatAmount(amount), isNot(contains('\u2066')));
      expect(formatAmount(amount), isNot(contains('\u2069')));
    }
    expect(formatMoney(4500, l10n), '45.00 ج.م');
    expect(formatMoney(0, l10n), '0.00 ج.م');
  });

  test('the implementation uses integer arithmetic only (no double)', () {
    final source = File('lib/core/format/money_format.dart').readAsStringSync();
    final code = source
        .split('\n')
        .where((line) => !line.trimLeft().startsWith('//'))
        .join('\n');
    expect(code, isNot(contains('double')));
    expect(code, isNot(contains('num ')));
    expect(code, isNot(contains('toStringAsFixed')));
    expect(code, isNot(contains(RegExp(r'[^~]/ '))), reason: 'only ~/');
  });
}
