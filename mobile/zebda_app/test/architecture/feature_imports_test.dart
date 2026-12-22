import 'dart:io';

import 'package:flutter_test/flutter_test.dart';

/// AC 12 (P4) / 04 §5 v1.7: features stay independent. A file under
/// `lib/features/<a>/` may import another feature `<b>` only along the
/// allow-list below, and nothing under `lib/core/` may import a feature
/// (`lib/app/` is the composition layer and may import any feature).
///
/// Allow-list (04 §5 v1.7): every feature -> `auth`; `auth` ->
/// `profile/domain` and `profile/data` only; `catalog` -> `cart`;
/// `catalog` -> `notifications` (M05 bell); `checkout` -> `cart`;
/// `checkout` -> `profile`.
void main() {
  test('the current tree follows the feature-import allow-list', () {
    final files = _handWrittenLib();
    expect(
      files.keys.where((p) => p.startsWith('lib/features/')),
      isNotEmpty,
      reason: 'there is feature code to scan',
    );

    expect(featureImportViolations(files), isEmpty);
  });

  group('self-test (fabricated trees)', () {
    test('a forbidden feature edge is reported with file and edge', () {
      final violations = featureImportViolations({
        'lib/features/cart/presentation/cart_screen.dart':
            "import '../../catalog/domain/catalog.dart';\n",
      });

      expect(violations, [
        'lib/features/cart/presentation/cart_screen.dart: cart -> catalog '
            '(lib/features/catalog/domain/catalog.dart)',
      ]);
    });

    test('core importing a feature is reported (relative and package)', () {
      final violations = featureImportViolations({
        'lib/core/network/x.dart':
            "import '../../features/auth/domain/auth_state.dart';\n"
            "import 'package:zebda_app/features/cart/domain/cart.dart';\n",
      });

      expect(violations, [
        'lib/core/network/x.dart: core -> auth '
            '(lib/features/auth/domain/auth_state.dart)',
        'lib/core/network/x.dart: core -> cart '
            '(lib/features/cart/domain/cart.dart)',
      ]);
    });

    test('auth may import only profile/domain and profile/data', () {
      final violations = featureImportViolations({
        'lib/features/auth/presentation/auth_controller.dart':
            "import '../../profile/domain/profile.dart';\n"
            "import '../../profile/data/profile_repository_provider.dart';\n"
            "import '../../profile/presentation/profile_providers.dart';\n",
      });

      expect(violations, [
        'lib/features/auth/presentation/auth_controller.dart: auth -> '
            'profile (lib/features/profile/presentation/profile_providers.dart)',
      ]);
    });

    test('allowed edges, same-feature, app and package imports pass', () {
      final violations = featureImportViolations({
        'lib/features/cart/presentation/a.dart':
            "import 'package:zebda_app/features/auth/domain/auth_state.dart';\n"
            "import '../../../core/ui/feedback.dart';\n"
            "import '../domain/cart.dart';\n"
            "import 'package:go_router/go_router.dart';\n"
            "import 'dart:async';\n",
        'lib/features/catalog/presentation/b.dart':
            "import '../../cart/domain/cart.dart';\n"
            "export '../../notifications/presentation/bell.dart';\n",
        'lib/features/checkout/presentation/c.dart':
            "import '../../cart/domain/cart.dart';\n"
            "import '../../profile/presentation/profile_providers.dart'\n"
            '    show AddressesController;\n',
        'lib/app/router.dart':
            "import '../features/orders/presentation/orders_screen.dart';\n",
      });

      expect(violations, isEmpty);
    });

    test('export directives and reverse edges are checked too', () {
      final violations = featureImportViolations({
        'lib/features/cart/presentation/a.dart':
            "export '../../checkout/domain/checkout.dart';\n",
        'lib/features/notifications/presentation/b.dart':
            "import '../../catalog/domain/catalog.dart';\n",
      });

      expect(violations, hasLength(2));
      expect(violations.first, contains('cart -> checkout'));
      expect(violations.last, contains('notifications -> catalog'));
    });

    test('generated files are skipped by the scanner', () {
      expect(isScannedSource('lib/features/a/x.g.dart'), isFalse);
      expect(isScannedSource('lib/features/a/x.freezed.dart'), isFalse);
      expect(isScannedSource('lib/features/a/x.dart'), isTrue);
    });
  });
}

/// Allowed cross-feature edges: importer -> imported features. `auth` is
/// allowed from every feature and handled separately.
const _allowed = <String, Set<String>>{
  'catalog': {'cart', 'notifications'},
  'checkout': {'cart', 'profile'},
};

/// The only parts of `profile` that `auth` may import (P1 F3).
const _authMayImportFromProfile = ['domain/', 'data/'];

final _directive = RegExp(
  r'''^\s*(?:import|export)\s+['"]([^'"]+)['"]''',
  multiLine: true,
);

bool isScannedSource(String path) =>
    path.endsWith('.dart') &&
    !path.endsWith('.g.dart') &&
    !path.endsWith('.freezed.dart');

/// Every hand-written `lib/core/**` and `lib/features/**` file, keyed by
/// its package-relative path with forward slashes.
Map<String, String> _handWrittenLib() => {
  for (final file in Directory('lib').listSync(recursive: true))
    if (file is File)
      if (file.path.replaceAll(r'\', '/') case final path
          when isScannedSource(path) &&
              (path.startsWith('lib/features/') ||
                  path.startsWith('lib/core/')) &&
              !path.startsWith('lib/core/api/generated/'))
        path: file.readAsStringSync(),
};

/// Pure check over [files] (path -> source): one message per forbidden
/// edge, `<file>: <from> -> <to> (<imported file>)`.
List<String> featureImportViolations(Map<String, String> files) {
  final violations = <String>[];
  for (final MapEntry(key: path, value: source) in files.entries) {
    final from = _area(path);
    if (from == null) {
      continue;
    }
    for (final match in _directive.allMatches(source)) {
      final target = _resolve(path, match.group(1)!);
      if (target == null || !target.startsWith('lib/features/')) {
        continue;
      }
      final to = _area(target)!;
      if (!_isAllowed(from, to, target)) {
        violations.add('$path: $from -> $to ($target)');
      }
    }
  }
  return violations;
}

/// `core` for `lib/core/**`, the feature name for `lib/features/<f>/**`,
/// `null` for anything else (`lib/app/`, `lib/l10n/`, entry points).
String? _area(String path) {
  if (path.startsWith('lib/core/')) {
    return 'core';
  }
  final segments = path.split('/');
  if (segments.length > 3 && segments[1] == 'features') {
    return segments[2];
  }
  return null;
}

bool _isAllowed(String from, String to, String target) {
  if (from == 'core') {
    return false;
  }
  if (from == to || to == 'auth') {
    return true;
  }
  if (from == 'auth') {
    final inFeature = target.substring('lib/features/$to/'.length);
    return to == 'profile' &&
        _authMayImportFromProfile.any(inFeature.startsWith);
  }
  return _allowed[from]?.contains(to) ?? false;
}

/// Resolves [uri] imported by [importer] to a `lib/...` path, or `null`
/// for `dart:` and other packages.
String? _resolve(String importer, String uri) {
  const self = 'package:zebda_app/';
  if (uri.startsWith(self)) {
    return 'lib/${uri.substring(self.length)}';
  }
  if (uri.contains(':')) {
    return null;
  }
  final resolved = Uri.parse(importer).resolve(uri).path;
  return resolved.startsWith('lib/') ? resolved : null;
}
