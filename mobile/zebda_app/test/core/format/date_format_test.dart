import 'package:flutter/widgets.dart' show Locale;
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/format/date_format.dart';
import 'package:zebda_app/l10n/gen/app_localizations.dart';

/// C2-2 (07 v1.9, 13 §10): UTC instants shown in Africa/Cairo time (with
/// Egypt's daylight saving time), Arabic month names, Western digits.
void main() {
  final arabicIndicDigit = RegExp('[\u0660-\u0669\u06F0-\u06F9]');

  test('winter instant: UTC+2', () {
    final utc = DateTime.utc(2026, 1, 15, 10, 5);

    expect(toCairo(utc).hour, 12);
    expect(formatCairoDate(utc), '15 يناير 2026');
    expect(formatCairoDateTime(utc), '15 يناير، 12:05');
  });

  test('summer instant: UTC+3 (daylight saving time)', () {
    final utc = DateTime.utc(2026, 7, 15, 10, 5);

    expect(toCairo(utc).hour, 13);
    expect(formatCairoDate(utc), '15 يوليو 2026');
    expect(formatCairoDateTime(utc), '15 يوليو، 13:05');
  });

  test('day boundary: 22:30 UTC is already the next day in Cairo', () {
    final utc = DateTime.utc(2026, 12, 21, 22, 30);

    expect(formatCairoDate(utc), '22 ديسمبر 2026');
    expect(formatCairoDateTime(utc), '22 ديسمبر، 00:30');
  });

  test('a local (non-UTC) DateTime is converted by its instant', () {
    final utc = DateTime.utc(2026, 12, 22, 10);

    expect(formatCairoDate(utc.toLocal()), formatCairoDate(utc));
  });

  test('Western digits only, never Arabic-Indic', () {
    for (final utc in [
      DateTime.utc(2026, 1, 1),
      DateTime.utc(2026, 9, 30, 21, 59),
      DateTime.utc(2027, 3, 8, 23, 59),
    ]) {
      expect(formatCairoDate(utc), isNot(contains(arabicIndicDigit)));
      expect(formatCairoDateTime(utc), isNot(contains(arabicIndicDigit)));
    }
  });

  test('initCairoDates is idempotent', () {
    initCairoDates();
    initCairoDates();
    expect(formatCairoDate(DateTime.utc(2026, 5, 1, 12)), '1 مايو 2026');
  });

  group('formatRelativeCairo (M21, P4 C4)', () {
    final l10n = lookupAppLocalizations(const Locale('ar'));
    // 22 December 2026, 14:00 Cairo.
    final now = DateTime.utc(2026, 12, 22, 12);
    String at(Duration age) =>
        formatRelativeCairo(now.subtract(age), now, l10n);

    test('under a minute (and a clock slightly behind): «الآن»', () {
      expect(at(Duration.zero), 'الآن');
      expect(at(const Duration(seconds: 59)), 'الآن');
      expect(at(const Duration(seconds: -30)), 'الآن');
    });

    test('under an hour: minutes, with Arabic plurals', () {
      expect(at(const Duration(minutes: 1)), 'منذ دقيقة');
      expect(at(const Duration(minutes: 2)), 'منذ دقيقتين');
      expect(at(const Duration(minutes: 5)), 'منذ 5 دقائق');
      expect(at(const Duration(minutes: 15, seconds: 40)), 'منذ 15 دقيقة');
      expect(at(const Duration(minutes: 59, seconds: 59)), 'منذ 59 دقيقة');
    });

    test('under 24 hours: hours, also across midnight', () {
      expect(at(const Duration(hours: 1)), 'منذ ساعة');
      expect(at(const Duration(hours: 2)), 'منذ ساعتين');
      expect(at(const Duration(hours: 3)), 'منذ 3 ساعات');
      expect(at(const Duration(hours: 23, minutes: 59)), 'منذ 23 ساعة');
    });

    test('24 hours or more on the previous Cairo day: «أمس»', () {
      // 21 December, 08:00 Cairo.
      expect(at(const Duration(hours: 30)), 'أمس');
      // 21 December, 00:30 Cairo (still the previous Cairo day).
      final early = DateTime.utc(2026, 12, 20, 22, 30);
      expect(formatRelativeCairo(early, now, l10n), 'أمس');
    });

    test('older: the Cairo date; month and year boundaries', () {
      expect(at(const Duration(days: 3)), '19 ديسمبر 2026');
      final newYear = DateTime.utc(2027, 1, 1, 10);
      expect(
        formatRelativeCairo(DateTime.utc(2026, 12, 31, 8), newYear, l10n),
        'أمس',
      );
      expect(
        formatRelativeCairo(DateTime.utc(2026, 12, 30, 8), newYear, l10n),
        '30 ديسمبر 2026',
      );
    });

    test('Western digits only', () {
      expect(at(const Duration(minutes: 7)), isNot(contains('٧')));
      expect(at(const Duration(days: 10)), '12 ديسمبر 2026');
    });
  });
}
