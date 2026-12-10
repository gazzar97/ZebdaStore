import 'package:material_ui/material_ui.dart';

/// App theme: Material 3, Cairo font (bundled, OFL 1.1), light only.
abstract final class AppTheme {
  static const fontFamily = 'Cairo';

  /// Butter yellow; refine with the design later.
  static const seedColor = Color(0xFFF2B705);

  static ThemeData light() {
    final base = ThemeData(
      useMaterial3: true,
      fontFamily: fontFamily,
      colorScheme: ColorScheme.fromSeed(seedColor: seedColor),
    );
    return base.copyWith(
      textTheme: _withWeightAxis(base.textTheme),
      primaryTextTheme: _withWeightAxis(base.primaryTextTheme),
    );
  }

  /// Cairo ships only as a variable font, whose default instance is not
  /// Regular; Flutter does not map [FontWeight] onto the `wght` axis, so set
  /// it explicitly from each style's weight.
  static TextTheme _withWeightAxis(TextTheme theme) {
    TextStyle? apply(TextStyle? style) => style?.copyWith(
      fontVariations: [
        FontVariation.weight(
          (style.fontWeight ?? FontWeight.normal).value.toDouble(),
        ),
      ],
    );

    return theme.copyWith(
      displayLarge: apply(theme.displayLarge),
      displayMedium: apply(theme.displayMedium),
      displaySmall: apply(theme.displaySmall),
      headlineLarge: apply(theme.headlineLarge),
      headlineMedium: apply(theme.headlineMedium),
      headlineSmall: apply(theme.headlineSmall),
      titleLarge: apply(theme.titleLarge),
      titleMedium: apply(theme.titleMedium),
      titleSmall: apply(theme.titleSmall),
      bodyLarge: apply(theme.bodyLarge),
      bodyMedium: apply(theme.bodyMedium),
      bodySmall: apply(theme.bodySmall),
      labelLarge: apply(theme.labelLarge),
      labelMedium: apply(theme.labelMedium),
      labelSmall: apply(theme.labelSmall),
    );
  }
}
