import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/app/routes.dart';
import 'package:zebda_app/app/theme/app_theme.dart';
import 'package:zebda_app/app/theme/app_tokens.dart';
import 'package:zebda_app/app/theme/zebda_colors.dart';
import 'package:zebda_app/features/server_status/domain/server_status.dart';
import 'package:zebda_app/features/server_status/presentation/server_status_screen.dart';
import 'package:zebda_app/l10n/gen/app_localizations.dart';

import '../../support/mocks.dart';
import '../../support/pump_app.dart';

/// DS B1-B4, B9 (docs/13 §12): the Dart mirror equals the canonical
/// `design/tokens.json`, the theme is built from it and equals the seed
/// scheme, and the rendered type scale matches the tokens.
void main() {
  final json = jsonDecode(
    File('../../design/tokens.json').readAsStringSync(),
  ) as Map<String, Object?>;
  Map<String, Object?> section(String name) =>
      json[name]! as Map<String, Object?>;

  /// Asserts that [dart] and the JSON [section] have the same keys (no
  /// missing, no extra token) and equal values.
  void expectMirror(
    Map<String, Object?> jsonSection,
    Map<String, Object> dart, {
    Object Function(Object? jsonValue)? convertJson,
    Object Function(Object dartValue)? convertDart,
  }) {
    expect(
      dart.keys.toSet(),
      jsonSection.keys.toSet(),
      reason: 'Dart mirror keys must equal the JSON keys',
    );
    for (final key in jsonSection.keys) {
      final expected = (convertJson ?? (v) => v!)(jsonSection[key]);
      final actual = (convertDart ?? (v) => v)(dart[key]!);
      expect(actual, expected, reason: key);
    }
  }

  int argb(Object? hex) {
    final s = hex! as String;
    expect(s, matches(RegExp(r'^#[0-9A-F]{6}$')));
    return 0xFF000000 | int.parse(s.substring(1), radix: 16);
  }

  double number(Object? v) => (v! as num).toDouble();

  const colors = <String, Object>{
    'brand': AppColors.brand,
    'primary': AppColors.primary,
    'onPrimary': AppColors.onPrimary,
    'primaryContainer': AppColors.primaryContainer,
    'onPrimaryContainer': AppColors.onPrimaryContainer,
    'primaryFixed': AppColors.primaryFixed,
    'primaryFixedDim': AppColors.primaryFixedDim,
    'onPrimaryFixed': AppColors.onPrimaryFixed,
    'onPrimaryFixedVariant': AppColors.onPrimaryFixedVariant,
    'secondary': AppColors.secondary,
    'onSecondary': AppColors.onSecondary,
    'secondaryContainer': AppColors.secondaryContainer,
    'onSecondaryContainer': AppColors.onSecondaryContainer,
    'tertiary': AppColors.tertiary,
    'onTertiary': AppColors.onTertiary,
    'tertiaryContainer': AppColors.tertiaryContainer,
    'onTertiaryContainer': AppColors.onTertiaryContainer,
    'error': AppColors.error,
    'onError': AppColors.onError,
    'errorContainer': AppColors.errorContainer,
    'onErrorContainer': AppColors.onErrorContainer,
    'surface': AppColors.surface,
    'onSurface': AppColors.onSurface,
    'onSurfaceVariant': AppColors.onSurfaceVariant,
    'surfaceDim': AppColors.surfaceDim,
    'surfaceBright': AppColors.surfaceBright,
    'surfaceContainerLowest': AppColors.surfaceContainerLowest,
    'surfaceContainerLow': AppColors.surfaceContainerLow,
    'surfaceContainer': AppColors.surfaceContainer,
    'surfaceContainerHigh': AppColors.surfaceContainerHigh,
    'surfaceContainerHighest': AppColors.surfaceContainerHighest,
    'outline': AppColors.outline,
    'outlineVariant': AppColors.outlineVariant,
    'shadow': AppColors.shadow,
    'scrim': AppColors.scrim,
    'inverseSurface': AppColors.inverseSurface,
    'onInverseSurface': AppColors.onInverseSurface,
    'inversePrimary': AppColors.inversePrimary,
    'surfaceTint': AppColors.surfaceTint,
    'success': AppColors.success,
    'onSuccess': AppColors.onSuccess,
    'successContainer': AppColors.successContainer,
    'onSuccessContainer': AppColors.onSuccessContainer,
    'warning': AppColors.warning,
    'onWarning': AppColors.onWarning,
    'warningContainer': AppColors.warningContainer,
    'onWarningContainer': AppColors.onWarningContainer,
    'info': AppColors.info,
    'onInfo': AppColors.onInfo,
    'infoContainer': AppColors.infoContainer,
    'onInfoContainer': AppColors.onInfoContainer,
  };

  /// The Material 3 roles of docs/13 §3.1 (every `color.*` key except the
  /// brand seed and the 12 semantic status colours).
  final roles = <String, Color Function(ColorScheme)>{
    'primary': (s) => s.primary,
    'onPrimary': (s) => s.onPrimary,
    'primaryContainer': (s) => s.primaryContainer,
    'onPrimaryContainer': (s) => s.onPrimaryContainer,
    'primaryFixed': (s) => s.primaryFixed,
    'primaryFixedDim': (s) => s.primaryFixedDim,
    'onPrimaryFixed': (s) => s.onPrimaryFixed,
    'onPrimaryFixedVariant': (s) => s.onPrimaryFixedVariant,
    'secondary': (s) => s.secondary,
    'onSecondary': (s) => s.onSecondary,
    'secondaryContainer': (s) => s.secondaryContainer,
    'onSecondaryContainer': (s) => s.onSecondaryContainer,
    'tertiary': (s) => s.tertiary,
    'onTertiary': (s) => s.onTertiary,
    'tertiaryContainer': (s) => s.tertiaryContainer,
    'onTertiaryContainer': (s) => s.onTertiaryContainer,
    'error': (s) => s.error,
    'onError': (s) => s.onError,
    'errorContainer': (s) => s.errorContainer,
    'onErrorContainer': (s) => s.onErrorContainer,
    'surface': (s) => s.surface,
    'onSurface': (s) => s.onSurface,
    'onSurfaceVariant': (s) => s.onSurfaceVariant,
    'surfaceDim': (s) => s.surfaceDim,
    'surfaceBright': (s) => s.surfaceBright,
    'surfaceContainerLowest': (s) => s.surfaceContainerLowest,
    'surfaceContainerLow': (s) => s.surfaceContainerLow,
    'surfaceContainer': (s) => s.surfaceContainer,
    'surfaceContainerHigh': (s) => s.surfaceContainerHigh,
    'surfaceContainerHighest': (s) => s.surfaceContainerHighest,
    'outline': (s) => s.outline,
    'outlineVariant': (s) => s.outlineVariant,
    'shadow': (s) => s.shadow,
    'scrim': (s) => s.scrim,
    'inverseSurface': (s) => s.inverseSurface,
    'onInverseSurface': (s) => s.onInverseSurface,
    'inversePrimary': (s) => s.inversePrimary,
    'surfaceTint': (s) => s.surfaceTint,
  };

  const semantic = <String, Color Function(ZebdaColors)>{
    'success': _success,
    'onSuccess': _onSuccess,
    'successContainer': _successContainer,
    'onSuccessContainer': _onSuccessContainer,
    'warning': _warning,
    'onWarning': _onWarning,
    'warningContainer': _warningContainer,
    'onWarningContainer': _onWarningContainer,
    'info': _info,
    'onInfo': _onInfo,
    'infoContainer': _infoContainer,
    'onInfoContainer': _onInfoContainer,
  };

  final typeStyles = <String, TextStyle? Function(TextTheme)>{
    'displayLarge': (t) => t.displayLarge,
    'displayMedium': (t) => t.displayMedium,
    'displaySmall': (t) => t.displaySmall,
    'headlineLarge': (t) => t.headlineLarge,
    'headlineMedium': (t) => t.headlineMedium,
    'headlineSmall': (t) => t.headlineSmall,
    'titleLarge': (t) => t.titleLarge,
    'titleMedium': (t) => t.titleMedium,
    'titleSmall': (t) => t.titleSmall,
    'bodyLarge': (t) => t.bodyLarge,
    'bodyMedium': (t) => t.bodyMedium,
    'bodySmall': (t) => t.bodySmall,
    'labelLarge': (t) => t.labelLarge,
    'labelMedium': (t) => t.labelMedium,
    'labelSmall': (t) => t.labelSmall,
  };

  const spaceTokens = <String, Object>{
    '0': AppSpacing.space0,
    '1': AppSpacing.space1,
    '2': AppSpacing.space2,
    '3': AppSpacing.space3,
    '4': AppSpacing.space4,
    '5': AppSpacing.space5,
    '6': AppSpacing.space6,
    '8': AppSpacing.space8,
    '10': AppSpacing.space10,
    '12': AppSpacing.space12,
    '16': AppSpacing.space16,
    '24': AppSpacing.space24,
  };

  const radiusTokens = <String, Object>{
    'none': AppRadius.none,
    'xs': AppRadius.xs,
    'sm': AppRadius.sm,
    'md': AppRadius.md,
    'lg': AppRadius.lg,
    'xl': AppRadius.xl,
    'full': AppRadius.full,
  };

  const elevationTokens = <String, Object>{
    'level0': AppElevation.level0,
    'level1': AppElevation.level1,
    'level2': AppElevation.level2,
    'level3': AppElevation.level3,
    'level4': AppElevation.level4,
    'level5': AppElevation.level5,
  };

  const sizeTokens = <String, Object>{
    'minTouchTarget': AppSizes.minTouchTarget,
    'buttonMinWidth': AppSizes.buttonMinWidth,
    'buttonMinWidthWide': AppSizes.buttonMinWidthWide,
    'iconSmall': AppSizes.iconSmall,
    'icon': AppSizes.icon,
    'listItemHeight': AppSizes.listItemHeight,
    'appBarHeight': AppSizes.appBarHeight,
    'drawerWidth': AppSizes.drawerWidth,
    'contentMaxWidth': AppSizes.contentMaxWidth,
    'formMaxWidth': AppSizes.formMaxWidth,
    'borderWidth': AppSizes.borderWidth,
    'progressStrokeWidth': AppSizes.progressStrokeWidth,
    'linearProgressHeight': AppSizes.linearProgressHeight,
    'thumbnail': AppSizes.thumbnail,
    'imagePreview': AppSizes.imagePreview,
    'productCardWidth': AppSizes.productCardWidth,
    'categoryAvatar': AppSizes.categoryAvatar,
    'brandLogo': AppSizes.brandLogo,
    'splashLogo': AppSizes.splashLogo,
  };

  const typographyScalars = <String, Object>{
    'brandWeight': AppTypography.brandWeight,
  };

  group('B1 Dart tokens = design/tokens.json', () {
    test('schema version is 1', () {
      expect(json['schemaVersion'], 1);
    });

    test('color: every key, ARGB-equal, no extras', () {
      expectMirror(
        section('color'),
        colors,
        convertJson: argb,
        convertDart: (c) => (c as Color).toARGB32(),
      );
    });

    test('space', () {
      expectMirror(section('space'), spaceTokens, convertJson: number);
    });

    test('radius', () {
      expectMirror(section('radius'), radiusTokens, convertJson: number);
    });

    test('elevation', () {
      expectMirror(section('elevation'), elevationTokens, convertJson: number);
    });

    test('size', () {
      expectMirror(section('size'), sizeTokens, convertJson: number);
    });

    test('typography scalars', () {
      final scalars = {
        for (final e in section('typography').entries)
          if (e.value is num) e.key: e.value,
      };
      expectMirror(scalars, typographyScalars);
    });

    test('app_tokens.dart declares no constant outside the tables', () {
      // An extra Dart token left out of the tables above would otherwise
      // pass (S2): compare the declared names with the table keys.
      final source = File('lib/app/theme/app_tokens.dart').readAsStringSync();
      final declared = <String, Set<String>>{};
      final classes = RegExp(
        r'abstract final class (\w+)\s*\{(.*?)\n\}',
        dotAll: true,
      );
      final constant = RegExp(r'static const (?:\w+ )?(\w+)\s*=');
      for (final c in classes.allMatches(source)) {
        declared[c.group(1)!] = {
          for (final m in constant.allMatches(c.group(2)!)) m.group(1)!,
        };
      }
      expect(declared, {
        'AppColors': colors.keys.toSet(),
        'AppSpacing': {for (final k in spaceTokens.keys) 'space$k'},
        'AppRadius': radiusTokens.keys.toSet(),
        'AppElevation': elevationTokens.keys.toSet(),
        'AppSizes': sizeTokens.keys.toSet(),
        'AppTypography': typographyScalars.keys.toSet(),
      });
      // Every class in the file was parsed (none hides outside the scan).
      expect(
        RegExp(r'\bclass\s+\w+').allMatches(source).length,
        declared.length,
      );
      expect(
        RegExp(r'static const').allMatches(source).length,
        declared.values.fold<int>(0, (n, s) => n + s.length),
      );
    });

    test('typography styles are exactly the 15 M3 roles', () {
      final styles = {
        for (final e in section('typography').entries)
          if (e.value is Map) e.key,
      };
      expect(styles, typeStyles.keys.toSet());
    });

    test('font family', () {
      expect(section('font')['family'], AppTheme.fontFamily);
    });

    test('the role and semantic tables cover every colour but brand', () {
      expect({
        ...roles.keys,
        ...semantic.keys,
        'brand',
      }, section('color').keys.toSet());
      expect(roles.keys.toSet().intersection(semantic.keys.toSet()), isEmpty);
    });
  });

  group('B2 colour scheme = tokens = seed', () {
    final scheme = AppTheme.light().colorScheme;
    final seeded = ColorScheme.fromSeed(seedColor: AppColors.brand);

    test('light, seeded from the brand colour', () {
      expect(scheme.brightness, Brightness.light);
      expect(AppTheme.seedColor, AppColors.brand);
    });

    for (final role in roles.entries) {
      test(role.key, () {
        final token = colors[role.key]! as Color;
        expect(role.value(scheme), token, reason: 'theme vs AppColors');
        expect(role.value(seeded), token, reason: 'fromSeed vs AppColors');
      });
    }
  });

  group('B3/B9 type scale', () {
    final tokens = section('typography');

    testWidgets('rendered ar textTheme matches typography.*', (tester) async {
      final repository = MockServerStatusRepository();
      when(() => repository.check()).thenAnswer(
        (_) async => ServerStatus(serverTimeUtc: DateTime.utc(2026)),
      );
      await pumpZebdaApp(
        tester,
        serverStatus: repository,
        location: AppRoutes.serverStatus,
      );
      await tester.pumpAndSettle();
      final context = tester.element(find.byType(ServerStatusScreen));
      expect(Localizations.localeOf(context), const Locale('ar'));
      final rendered = Theme.of(context).textTheme;

      for (final entry in typeStyles.entries) {
        final token = tokens[entry.key]! as Map<String, Object?>;
        final style = entry.value(rendered)!;
        final reason = entry.key;
        expect(style.fontSize, number(token['size']), reason: reason);
        expect(style.fontWeight?.value, token['weight'], reason: reason);
        expect(
          style.height,
          closeTo(number(token['height']), 0.001),
          reason: reason,
        );
        expect(style.letterSpacing, 0, reason: reason);
        expect(number(token['letterSpacing']), 0, reason: reason);
        expect(style.fontFamily, 'Cairo', reason: reason);
        expect(style.fontVariations?.where((v) => v.axis == 'wght'), [
          FontVariation.weight(number(token['weight'])),
        ], reason: reason);
      }
    });

    for (final entry in typeStyles.entries) {
      final weight = (tokens[entry.key]! as Map<String, Object?>)['weight'];
      testWidgets('${entry.key} carries FontVariation(wght, $weight)', (
        tester,
      ) async {
        late TextTheme rendered;
        await tester.pumpWidget(
          MaterialApp(
            locale: const Locale('ar'),
            supportedLocales: AppLocalizations.supportedLocales,
            localizationsDelegates: AppLocalizations.localizationsDelegates,
            theme: AppTheme.light(),
            home: Builder(
              builder: (context) {
                rendered = Theme.of(context).textTheme;
                return const SizedBox.shrink();
              },
            ),
          ),
        );
        expect(entry.value(rendered)!.fontVariations, [
          FontVariation.weight(number(weight)),
        ]);
      });
    }

    test('AppTheme.light() text themes have letter spacing 0 (D-036)', () {
      final theme = AppTheme.light();
      for (final textTheme in [theme.textTheme, theme.primaryTextTheme]) {
        for (final entry in typeStyles.entries) {
          expect(entry.value(textTheme)!.letterSpacing, 0, reason: entry.key);
        }
      }
    });
  });

  group('B4 ZebdaColors', () {
    test('registered on the theme and equal to the semantic tokens', () {
      final extension = AppTheme.light().extension<ZebdaColors>();
      expect(extension, isNotNull);
      expect(extension, ZebdaColors.light);
      for (final entry in semantic.entries) {
        expect(entry.value(extension!), colors[entry.key], reason: entry.key);
      }
    });

    testWidgets('of(context) reads the theme and falls back to light', (
      tester,
    ) async {
      const custom = ZebdaColors(
        success: AppColors.primary,
        onSuccess: AppColors.primary,
        successContainer: AppColors.primary,
        onSuccessContainer: AppColors.primary,
        warning: AppColors.primary,
        onWarning: AppColors.primary,
        warningContainer: AppColors.primary,
        onWarningContainer: AppColors.primary,
        info: AppColors.primary,
        onInfo: AppColors.primary,
        infoContainer: AppColors.primary,
        onInfoContainer: AppColors.primary,
      );
      late ZebdaColors fromTheme;
      late ZebdaColors fallback;
      await tester.pumpWidget(
        MaterialApp(
          theme: ThemeData(extensions: const [custom]),
          home: Builder(
            builder: (context) {
              fromTheme = ZebdaColors.of(context);
              return Theme(
                data: ThemeData(),
                child: Builder(
                  builder: (context) {
                    fallback = ZebdaColors.of(context);
                    return const SizedBox.shrink();
                  },
                ),
              );
            },
          ),
        ),
      );
      expect(fromTheme, custom);
      expect(fallback, ZebdaColors.light);
    });

    test('copyWith replaces only the given colours', () {
      const light = ZebdaColors.light;
      expect(light.copyWith(), light);
      for (final entry in semantic.entries) {
        final changed = _copyWithOne(light, entry.key, AppColors.brand);
        expect(entry.value(changed), AppColors.brand, reason: entry.key);
        for (final other in semantic.entries) {
          if (other.key == entry.key) continue;
          expect(
            other.value(changed),
            other.value(light),
            reason: '${entry.key} -> ${other.key}',
          );
        }
      }
    });

    test('lerp interpolates every colour and ignores other types', () {
      const light = ZebdaColors.light;
      final target = _copyAll(light, AppColors.shadow);
      expect(light.lerp(target, 0), light);
      expect(light.lerp(target, 1), target);
      final half = light.lerp(target, 0.5);
      for (final entry in semantic.entries) {
        expect(
          entry.value(half),
          Color.lerp(entry.value(light), AppColors.shadow, 0.5),
          reason: entry.key,
        );
      }
      expect(light.lerp(null, 0.5), same(light));
    });

    test('equality and hashCode', () {
      final copy = ZebdaColors.light.copyWith();
      expect(copy == ZebdaColors.light, isTrue);
      expect(copy.hashCode, ZebdaColors.light.hashCode);
      expect(
        ZebdaColors.light == ZebdaColors.light.copyWith(info: AppColors.brand),
        isFalse,
      );
    });
  });
}

Color _success(ZebdaColors c) => c.success;
Color _onSuccess(ZebdaColors c) => c.onSuccess;
Color _successContainer(ZebdaColors c) => c.successContainer;
Color _onSuccessContainer(ZebdaColors c) => c.onSuccessContainer;
Color _warning(ZebdaColors c) => c.warning;
Color _onWarning(ZebdaColors c) => c.onWarning;
Color _warningContainer(ZebdaColors c) => c.warningContainer;
Color _onWarningContainer(ZebdaColors c) => c.onWarningContainer;
Color _info(ZebdaColors c) => c.info;
Color _onInfo(ZebdaColors c) => c.onInfo;
Color _infoContainer(ZebdaColors c) => c.infoContainer;
Color _onInfoContainer(ZebdaColors c) => c.onInfoContainer;

ZebdaColors _copyWithOne(ZebdaColors c, String key, Color value) =>
    switch (key) {
      'success' => c.copyWith(success: value),
      'onSuccess' => c.copyWith(onSuccess: value),
      'successContainer' => c.copyWith(successContainer: value),
      'onSuccessContainer' => c.copyWith(onSuccessContainer: value),
      'warning' => c.copyWith(warning: value),
      'onWarning' => c.copyWith(onWarning: value),
      'warningContainer' => c.copyWith(warningContainer: value),
      'onWarningContainer' => c.copyWith(onWarningContainer: value),
      'info' => c.copyWith(info: value),
      'onInfo' => c.copyWith(onInfo: value),
      'infoContainer' => c.copyWith(infoContainer: value),
      'onInfoContainer' => c.copyWith(onInfoContainer: value),
      _ => throw ArgumentError(key),
    };

ZebdaColors _copyAll(ZebdaColors c, Color value) => c.copyWith(
  success: value,
  onSuccess: value,
  successContainer: value,
  onSuccessContainer: value,
  warning: value,
  onWarning: value,
  warningContainer: value,
  onWarningContainer: value,
  info: value,
  onInfo: value,
  infoContainer: value,
  onInfoContainer: value,
);
