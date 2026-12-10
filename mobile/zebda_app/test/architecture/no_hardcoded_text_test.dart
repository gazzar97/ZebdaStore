import 'dart:io';

import 'package:flutter_test/flutter_test.dart';

/// AC 14 / NFR-17: user-visible text only comes from `app_ar.arb` (or a
/// server Problem `title`), so hand-written app code under `lib/` must not
/// contain Arabic text or `Text('literal')` widgets.
void main() {
  final handWritten = Directory('lib')
      .listSync(recursive: true)
      .whereType<File>()
      .where((f) => f.path.endsWith('.dart'))
      .where((f) {
        final p = f.path.replaceAll(r'\', '/');
        return !p.endsWith('.g.dart') &&
            !p.endsWith('.freezed.dart') &&
            !p.contains('lib/core/api/generated/') &&
            !p.contains('lib/l10n/gen/');
      })
      .toList();

  test('there is hand-written code to scan', () {
    expect(handWritten, isNotEmpty);
  });

  test('no Arabic literals in hand-written lib code', () {
    final arabic = RegExp('[؀-ۿ]');
    final offenders = [
      for (final f in handWritten)
        if (arabic.hasMatch(f.readAsStringSync())) f.path,
    ];
    expect(offenders, isEmpty);
  });

  test('no Text widgets with string literals', () {
    final literalText = RegExp(r'''Text\(\s*['"]''');
    final offenders = [
      for (final f in handWritten)
        if (literalText.hasMatch(f.readAsStringSync())) f.path,
    ];
    expect(offenders, isEmpty);
  });
}
