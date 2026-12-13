import 'dart:io';

import 'package:flutter_test/flutter_test.dart';

/// AC 14 (P0.9) / AC 13 (P1) / NFR-17: user-visible text only comes from
/// `app_ar.arb` (or a server Problem `title`), so hand-written app code
/// under `lib/` must not contain Arabic text, `Text('literal')` widgets or
/// literals in user-visible widget properties.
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

  /// `tooltip:`, semantic labels and input-decoration texts followed by a
  /// non-empty string literal (P0.9 suggestion 2). An empty literal such as
  /// `counterText: ''` hides text and is allowed.
  final literalProperty = RegExp(
    r'\b(tooltip|semanticLabel|semanticsLabel|hintText|labelText|'
    r'''helperText|errorText|counterText)\s*:\s*r?(['"])(?!\2)''',
  );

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

  test('no string literals in user-visible widget properties', () {
    final offenders = [
      for (final f in handWritten)
        for (final m in literalProperty.allMatches(f.readAsStringSync()))
          '${f.path}: ${m.group(0)}',
    ];
    expect(offenders, isEmpty);
  });

  test('the property scan detects literals and allows localised values', () {
    expect(literalProperty.hasMatch("tooltip: 'x'"), isTrue);
    expect(literalProperty.hasMatch('hintText: "x"'), isTrue);
    expect(literalProperty.hasMatch("semanticLabel:\n  'x'"), isTrue);
    expect(literalProperty.hasMatch("helperText: r'x'"), isTrue);
    expect(
      literalProperty.hasMatch('labelText: l10n.phoneFieldLabel'),
      isFalse,
    );
    expect(literalProperty.hasMatch("counterText: ''"), isFalse);
  });
}
