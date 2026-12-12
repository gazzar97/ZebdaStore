import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/format/money_format.dart';
import 'package:zebda_app/l10n/gen/app_localizations_ar.dart';

/// P2 AC 4 (docs/13 §10).
void main() {
  final l10n = AppLocalizationsAr();

  const cases = {
    4500: '45.00 ج.م',
    125000: '1,250.00 ج.م',
    5: '0.05 ج.م',
    0: '0.00 ج.م',
    -500: '-5.00 ج.م',
    12550: '125.50 ج.م',
    99: '0.99 ج.م',
    100: '1.00 ج.م',
    99999: '999.99 ج.م',
    100000: '1,000.00 ج.م',
    123456789: '1,234,567.89 ج.م',
    10000000000: '100,000,000.00 ج.م',
    -125000: '-1,250.00 ج.م',
    -5: '-0.05 ج.م',
  };

  for (final MapEntry(key: piastres, value: expected) in cases.entries) {
    test('$piastres -> $expected', () {
      expect(formatMoney(piastres, l10n), expected);
    });
  }

  test('formatAmount has no currency', () {
    expect(formatAmount(125000), '1,250.00');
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
