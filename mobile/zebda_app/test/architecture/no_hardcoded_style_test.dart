import 'dart:io';

import 'package:flutter_test/flutter_test.dart';

/// DS B6/B9 (docs/13 §13, §8): hand-written `lib/` code outside
/// `lib/app/theme/` takes colours, text styles, spacing and sizes from the
/// theme and the design tokens (`AppSpacing`, `AppRadius`, `AppSizes`),
/// never from literals, and uses directional (start/end) layout only.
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
            !p.contains('lib/l10n/gen/') &&
            !p.contains('lib/app/theme/');
      })
      .toList();

  test('there is hand-written code to scan', () {
    expect(handWritten, isNotEmpty);
    expect(
      handWritten.map((f) => f.path.replaceAll(r'\', '/')),
      everyElement(isNot(contains('lib/app/theme/'))),
    );
  });

  for (final rule in _rules) {
    test('no ${rule.name}', () {
      final offenders = [
        for (final f in handWritten)
          for (final hit in rule.find(f.readAsStringSync())) '${f.path}: $hit',
      ];
      expect(offenders, isEmpty);
    });
  }

  group('self-test: each rule flags a bad sample and allows a good one', () {
    for (final rule in _rules) {
      for (final bad in rule.bad) {
        test('${rule.name} flags `$bad`', () {
          expect(rule.find(bad), isNotEmpty);
        });
      }
      for (final good in [...rule.good, ..._alwaysGood]) {
        test('${rule.name} allows `$good`', () {
          expect(rule.find(good), isEmpty);
        });
      }
    }
  });
}

/// A numeric literal other than `0` / `0.0` (identifier digits such as the
/// `4` in `space4` and member accesses such as `.5` are not literals).
const _nonZeroNumber = r'(?<![\w.])-?(?!0+(?:\.0+)?(?![\w.]))\d+(?:\.\d+)?';

/// Samples every rule must allow.
const _alwaysGood = [
  'AppSpacing.space4',
  'maxLines: 1',
  'padding: const EdgeInsets.all(AppSpacing.space6)',
  'const SizedBox(height: AppSpacing.space4)',
  'EdgeInsets.zero',
  'textTheme.headlineSmall?.copyWith(color: colors.error)',
];

final _rules = <_Rule>[
  _Rule.regex(
    'Color literals',
    RegExp(r'\bColor(\(\s*0x|\.fromARGB\(|\.fromRGBO\()'),
    bad: [
      'Color(0xFF775A0B)',
      'Color.fromARGB(255, 1, 2, 3)',
      'Color.fromRGBO(1, 2, 3, 1)',
    ],
    good: ['colors.primary', 'Color.lerp(a, b, t)'],
  ),
  _Rule.regex(
    'Colors.* other than Colors.transparent',
    RegExp(r'\bColors\.(?!transparent\b)'),
    bad: ['Colors.red', 'Colors.black54'],
    good: ['Colors.transparent', 'ZebdaColors.of(context)'],
  ),
  _Rule.regex(
    'TextStyle constructors',
    RegExp(r'\bTextStyle\s*\('),
    bad: ['TextStyle(color: c)', 'const TextStyle (fontSize: 12)'],
    good: ['TextStyle? style', 'textTheme.bodyLarge'],
  ),
  _Rule.regex(
    'font size, weight or family',
    RegExp(r'\b(fontSize|fontWeight|fontFamily)\s*:|\bFontWeight\.'),
    bad: ['fontSize: 14', 'fontWeight: w', 'FontWeight.bold', 'fontFamily: f'],
    good: ['textTheme.labelLarge'],
  ),
  _Rule.regex(
    'letterSpacing (D-036)',
    RegExp(r'\bletterSpacing\s*:'),
    bad: ['copyWith(letterSpacing: 8)', 'letterSpacing: 0'],
    good: ['textTheme.headlineSmall'],
  ),
  _Rule.numericArgs(
    'numeric literals in EdgeInsets/BorderRadius/Radius/BoxConstraints/Size',
    bad: [
      'Size(120, 48)',
      'Size.fromHeight(48)',
      'Size.square(20)',
      'EdgeInsets.all(24)',
      'EdgeInsets.symmetric(horizontal: 16)',
      'EdgeInsetsDirectional.fromSTEB(AppSpacing.space4, 8, 0, 0)',
      'EdgeInsetsDirectional.only(start: 4.5)',
      'BorderRadius.circular(12)',
      'BorderRadiusDirectional.only(topStart: Radius.circular(AppRadius.md), '
          'bottomEnd: Radius.circular(8))',
      'Radius.circular(8)',
      'BoxConstraints(minHeight: 48)',
      'BoxConstraints.tightFor(width: f(2))',
    ],
    good: [
      'EdgeInsets.only(bottom: AppSpacing.space4)',
      'EdgeInsetsDirectional.fromSTEB(AppSpacing.space4, 0, 0.0, AppSpacing.space2)',
      'BorderRadius.circular(AppRadius.md)',
      'BoxConstraints(minHeight: AppSizes.minTouchTarget)',
      'EdgeInsets.all(0)',
      'Size.fromHeight(AppSizes.minTouchTarget)',
      'Size(AppSizes.buttonMinWidth, AppSizes.minTouchTarget)',
      'PreferredSize(preferredSize: x, child: c)',
      'Size.zero',
    ],
  ),
  _Rule.regex(
    'numeric literals for sizes, gaps and elevation',
    RegExp(
      r'\b(height|width|size|elevation|spacing|runSpacing|minHeight|'
      r'minWidth|maxHeight|maxWidth|dimension|iconSize|minTileHeight|'
      r'strokeWidth|thickness|indent|endIndent|radius)\s*:\s*'
      '$_nonZeroNumber',
    ),
    bad: [
      'IconButton(iconSize: 24)',
      'ListTile(minTileHeight: 56)',
      'CircularProgressIndicator(strokeWidth: 2)',
      'Divider(thickness: 1)',
      'Divider(indent: 16)',
      'Divider(endIndent: 16)',
      'CircleAvatar(radius: 20)',
      'SizedBox(height: 16)',
      'SizedBox.square(dimension: 20)',
      'SizedBox(width: 8)',
      'Icon(i, size: 24)',
      'elevation: 1',
      'spacing: 8',
      'runSpacing: 4',
      'minHeight: 48',
      'minWidth: 120',
      'maxHeight: 2.5',
      'maxWidth:640',
    ],
    good: [
      'elevation: AppElevation.level1',
      'spacing: AppSpacing.space2',
      'size: AppSizes.icon',
      'height: 0',
      'minTileHeight: AppSizes.listItemHeight',
      'strokeWidth: AppSizes.progressStrokeWidth',
      'iconSize: AppSizes.icon',
      'thickness: AppSizes.borderWidth',
      'indent: AppSpacing.space4',
      'endIndent: AppSpacing.space4',
      'radius: AppSizes.iconSmall',
      'borderRadius: BorderRadius.circular(AppRadius.md)',
      'TextStyle? lineHeight',
    ],
  ),
  _Rule.regex(
    'physical left/right layout (RTL)',
    RegExp(
      r'\bEdgeInsets\.fromLTRB\b|'
      r'\bAlignment\.(top|center|bottom)(Left|Right)\b|'
      r'\bTextAlign\.(left|right)\b',
    ),
    bad: [
      'EdgeInsets.fromLTRB(a, b, c, d)',
      'Alignment.centerLeft',
      'Alignment.topRight',
      'Alignment.bottomLeft',
      'TextAlign.left',
      'TextAlign.right',
    ],
    good: [
      'EdgeInsetsDirectional.fromSTEB(a, b, c, d)',
      'AlignmentDirectional.centerStart',
      'Alignment.center',
      'TextAlign.start',
      'TextAlign.center',
    ],
  ),
  _Rule.callArgs(
    'left:/right: in EdgeInsets.only or Positioned (RTL)',
    RegExp(r'\b(EdgeInsets\.only|Positioned)\s*\('),
    RegExp(r'\b(left|right)\s*:'),
    bad: [
      'EdgeInsets.only(left: x)',
      'EdgeInsets.only(top: x, right: y)',
      'EdgeInsets.only(top: f(x), left: 4)',
      'Positioned(left: x, child: c)',
      'Positioned(top: g(1), right: x, child: c)',
    ],
    good: [
      'EdgeInsets.only(bottom: x)',
      'EdgeInsetsDirectional.only(start: x)',
      'PositionedDirectional(start: x, child: c)',
      'Positioned(top: f(x), child: Align(alignment: a))',
    ],
  ),
];

class _Rule {
  _Rule.regex(
    this.name,
    RegExp pattern, {
    required this.bad,
    required this.good,
  }) : find = ((source) => [
         for (final m in pattern.allMatches(source)) m.group(0)!,
       ]);

  /// Calls whose argument list (balanced parentheses, may span lines)
  /// contains a non-zero numeric literal.
  _Rule.numericArgs(this.name, {required this.bad, required this.good})
    : find = ((source) => _callArgOffenders(source, _styledCall, _number));

  /// Calls matching [call] whose balanced argument list matches [argument].
  _Rule.callArgs(
    this.name,
    RegExp call,
    RegExp argument, {
    required this.bad,
    required this.good,
  }) : find = ((source) => _callArgOffenders(source, call, argument));

  final String name;
  final List<String> Function(String source) find;
  final List<String> bad;
  final List<String> good;
}

final _styledCall = RegExp(
  r'\b(EdgeInsets|EdgeInsetsDirectional|BorderRadius|BorderRadiusDirectional|'
  r'Radius|BoxConstraints|Size)\b(\.\w+)?\s*\(',
);
final _number = RegExp(_nonZeroNumber);

/// Calls matching [call] (a pattern ending at the opening parenthesis)
/// whose balanced argument list contains a match of [argument].
List<String> _callArgOffenders(String source, RegExp call, RegExp argument) {
  final hits = <String>[];
  for (final m in call.allMatches(source)) {
    var depth = 1;
    var i = m.end;
    while (i < source.length && depth > 0) {
      final c = source[i];
      if (c == '(') depth++;
      if (c == ')') depth--;
      i++;
    }
    if (argument.hasMatch(source.substring(m.end, i))) {
      hits.add(source.substring(m.start, i));
    }
  }
  return hits;
}
