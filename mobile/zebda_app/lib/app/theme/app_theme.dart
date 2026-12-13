import 'package:material_ui/material_ui.dart';

import 'app_tokens.dart';
import 'zebda_colors.dart';

/// App theme: Material 3, Cairo font (bundled, OFL 1.1), light only, built
/// from the design tokens (`app_tokens.dart`, mirror of `design/tokens.json`;
/// guide docs/13-design-system.md).
abstract final class AppTheme {
  /// `font.family` of the design tokens.
  static const fontFamily = 'Cairo';

  /// The brand seed the colour roles were computed from.
  static const seedColor = AppColors.brand;

  static ThemeData light() {
    final base = ThemeData(
      useMaterial3: true,
      fontFamily: fontFamily,
      colorScheme: _lightScheme,
      extensions: const [ZebdaColors.light],
    );
    // The weights live in the M3 type geometry that `Theme.of` merges in
    // for the locale (`ar` is a tall script); the base text themes have none.
    final geometry = base.typography.geometryThemeFor(ScriptCategory.tall);
    return base.copyWith(
      textTheme: _withCairoAxes(base.textTheme, geometry),
      primaryTextTheme: _withCairoAxes(base.primaryTextTheme, geometry),
    );
  }

  /// The Material 3 light roles of docs/13 §3.1; equal to
  /// `ColorScheme.fromSeed(seedColor: AppColors.brand)` (asserted by a test).
  static const _lightScheme = ColorScheme(
    brightness: Brightness.light,
    primary: AppColors.primary,
    onPrimary: AppColors.onPrimary,
    primaryContainer: AppColors.primaryContainer,
    onPrimaryContainer: AppColors.onPrimaryContainer,
    primaryFixed: AppColors.primaryFixed,
    primaryFixedDim: AppColors.primaryFixedDim,
    onPrimaryFixed: AppColors.onPrimaryFixed,
    onPrimaryFixedVariant: AppColors.onPrimaryFixedVariant,
    secondary: AppColors.secondary,
    onSecondary: AppColors.onSecondary,
    secondaryContainer: AppColors.secondaryContainer,
    onSecondaryContainer: AppColors.onSecondaryContainer,
    tertiary: AppColors.tertiary,
    onTertiary: AppColors.onTertiary,
    tertiaryContainer: AppColors.tertiaryContainer,
    onTertiaryContainer: AppColors.onTertiaryContainer,
    error: AppColors.error,
    onError: AppColors.onError,
    errorContainer: AppColors.errorContainer,
    onErrorContainer: AppColors.onErrorContainer,
    surface: AppColors.surface,
    onSurface: AppColors.onSurface,
    onSurfaceVariant: AppColors.onSurfaceVariant,
    surfaceDim: AppColors.surfaceDim,
    surfaceBright: AppColors.surfaceBright,
    surfaceContainerLowest: AppColors.surfaceContainerLowest,
    surfaceContainerLow: AppColors.surfaceContainerLow,
    surfaceContainer: AppColors.surfaceContainer,
    surfaceContainerHigh: AppColors.surfaceContainerHigh,
    surfaceContainerHighest: AppColors.surfaceContainerHighest,
    outline: AppColors.outline,
    outlineVariant: AppColors.outlineVariant,
    shadow: AppColors.shadow,
    scrim: AppColors.scrim,
    inverseSurface: AppColors.inverseSurface,
    onInverseSurface: AppColors.onInverseSurface,
    inversePrimary: AppColors.inversePrimary,
    surfaceTint: AppColors.surfaceTint,
  );

  /// Cairo ships only as a variable font, whose default instance is not
  /// Regular; Flutter does not map [FontWeight] onto the `wght` axis, so set
  /// it explicitly from each style's rendered weight: the style's own weight
  /// if it has one, else the weight of the matching style in the `ar` M3
  /// [geometry] (400 or 500, docs/13 §4), else regular.
  ///
  /// Letter spacing is 0 for every style (D-036, docs/13 §4): the Material 3
  /// defaults (-0.25 to 0.5) add gaps between joined Arabic letters. The
  /// value set here wins over the M3 type geometry that `Theme.of` merges in.
  static TextTheme _withCairoAxes(TextTheme theme, TextTheme geometry) {
    TextStyle? apply(TextStyle? style, TextStyle? geometryStyle) =>
        style?.copyWith(
          letterSpacing: 0,
          fontVariations: [
            FontVariation.weight(
              (style.fontWeight ??
                      geometryStyle?.fontWeight ??
                      FontWeight.normal)
                  .value
                  .toDouble(),
            ),
          ],
        );

    return theme.copyWith(
      displayLarge: apply(theme.displayLarge, geometry.displayLarge),
      displayMedium: apply(theme.displayMedium, geometry.displayMedium),
      displaySmall: apply(theme.displaySmall, geometry.displaySmall),
      headlineLarge: apply(theme.headlineLarge, geometry.headlineLarge),
      headlineMedium: apply(theme.headlineMedium, geometry.headlineMedium),
      headlineSmall: apply(theme.headlineSmall, geometry.headlineSmall),
      titleLarge: apply(theme.titleLarge, geometry.titleLarge),
      titleMedium: apply(theme.titleMedium, geometry.titleMedium),
      titleSmall: apply(theme.titleSmall, geometry.titleSmall),
      bodyLarge: apply(theme.bodyLarge, geometry.bodyLarge),
      bodyMedium: apply(theme.bodyMedium, geometry.bodyMedium),
      bodySmall: apply(theme.bodySmall, geometry.bodySmall),
      labelLarge: apply(theme.labelLarge, geometry.labelLarge),
      labelMedium: apply(theme.labelMedium, geometry.labelMedium),
      labelSmall: apply(theme.labelSmall, geometry.labelSmall),
    );
  }
}
