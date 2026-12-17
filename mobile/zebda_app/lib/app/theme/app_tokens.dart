import 'package:material_ui/material_ui.dart';

// Zebda design tokens: a hand-written mirror of `design/tokens.json`
// (canonical, schemaVersion 1). Guide: docs/13-design-system.md (§11.1 name
// mapping, §12 sync rules). `test/app/theme/design_tokens_test.dart` fails
// when a value here drifts from the JSON or a token is missing or extra.
// Change the JSON (Architect) first, then this file.

/// `color.*`: the brand seed, the Material 3 light roles computed with
/// `ColorScheme.fromSeed(seedColor: brand)` and the harmonised semantic
/// status colours (docs/13 §3). Widgets read colours through
/// `Theme.of(context).colorScheme` and `ZebdaColors.of(context)`.
abstract final class AppColors {
  /// The seed. Logo/wordmark accents and illustrations only, never text.
  static const brand = Color(0xFFF2B705);

  static const primary = Color(0xFF775A0B);
  static const onPrimary = Color(0xFFFFFFFF);
  static const primaryContainer = Color(0xFFFFDF9D);
  static const onPrimaryContainer = Color(0xFF5B4300);
  static const primaryFixed = Color(0xFFFFDF9D);
  static const primaryFixedDim = Color(0xFFE9C16C);
  static const onPrimaryFixed = Color(0xFF251A00);
  static const onPrimaryFixedVariant = Color(0xFF5B4300);
  static const secondary = Color(0xFF6B5D3F);
  static const onSecondary = Color(0xFFFFFFFF);
  static const secondaryContainer = Color(0xFFF5E0BB);
  static const onSecondaryContainer = Color(0xFF52452A);
  static const tertiary = Color(0xFF4A6547);
  static const onTertiary = Color(0xFFFFFFFF);
  static const tertiaryContainer = Color(0xFFCCEBC4);
  static const onTertiaryContainer = Color(0xFF334D31);
  static const error = Color(0xFFBA1A1A);
  static const onError = Color(0xFFFFFFFF);
  static const errorContainer = Color(0xFFFFDAD6);
  static const onErrorContainer = Color(0xFF93000A);
  static const surface = Color(0xFFFFF8F2);
  static const onSurface = Color(0xFF1F1B13);
  static const onSurfaceVariant = Color(0xFF4D4639);
  static const surfaceDim = Color(0xFFE2D9CC);
  static const surfaceBright = Color(0xFFFFF8F2);
  static const surfaceContainerLowest = Color(0xFFFFFFFF);
  static const surfaceContainerLow = Color(0xFFFCF2E5);
  static const surfaceContainer = Color(0xFFF6ECDF);
  static const surfaceContainerHigh = Color(0xFFF1E7D9);
  static const surfaceContainerHighest = Color(0xFFEBE1D4);
  static const outline = Color(0xFF7F7667);
  static const outlineVariant = Color(0xFFD0C5B4);
  static const shadow = Color(0xFF000000);
  static const scrim = Color(0xFF000000);
  static const inverseSurface = Color(0xFF353027);
  static const onInverseSurface = Color(0xFFF9EFE2);
  static const inversePrimary = Color(0xFFE9C16C);
  static const surfaceTint = Color(0xFF775A0B);

  static const success = Color(0xFF4C662B);
  static const onSuccess = Color(0xFFFFFFFF);
  static const successContainer = Color(0xFFCEEDA3);
  static const onSuccessContainer = Color(0xFF364E15);
  static const warning = Color(0xFF7F5610);
  static const onWarning = Color(0xFFFFFFFF);
  static const warningContainer = Color(0xFFFFDDB2);
  static const onWarningContainer = Color(0xFF624000);
  static const info = Color(0xFF236488);
  static const onInfo = Color(0xFFFFFFFF);
  static const infoContainer = Color(0xFFC7E7FF);
  static const onInfoContainer = Color(0xFF004C6D);
}

/// `space.N` = N × 4 logical pixels (docs/13 §5.1).
abstract final class AppSpacing {
  static const double space0 = 0;
  static const double space1 = 4;
  static const double space2 = 8;
  static const double space3 = 12;
  static const double space4 = 16;
  static const double space5 = 20;
  static const double space6 = 24;
  static const double space8 = 32;
  static const double space10 = 40;
  static const double space12 = 48;
  static const double space16 = 64;
  static const double space24 = 96;
}

/// `radius.*` (docs/13 §5.3). Material components already use these
/// shapes by default; do not override shapes in widgets.
abstract final class AppRadius {
  static const double none = 0;
  static const double xs = 4;
  static const double sm = 8;
  static const double md = 12;
  static const double lg = 16;
  static const double xl = 28;
  static const double full = 9999;
}

/// `elevation.levelN` in dp (docs/13 §5.4).
abstract final class AppElevation {
  static const double level0 = 0;
  static const double level1 = 1;
  static const double level2 = 3;
  static const double level3 = 6;
  static const double level4 = 8;
  static const double level5 = 12;
}

/// `size.*` (docs/13 §5.2).
abstract final class AppSizes {
  /// Minimum interactive target (48 dp, docs/13 §9).
  static const double minTouchTarget = 48;
  static const double buttonMinWidth = 120;
  static const double buttonMinWidthWide = 160;
  static const double iconSmall = 20;
  static const double icon = 24;

  /// M3 one-line list item height.
  static const double listItemHeight = 56;
  static const double appBarHeight = 64;
  static const double drawerWidth = 240;
  static const double contentMaxWidth = 640;
  static const double formMaxWidth = 420;
  static const double borderWidth = 1;
  static const double progressStrokeWidth = 2;
  static const double linearProgressHeight = 4;

  /// Square product/category thumbnail in lists.
  static const double thumbnail = 56;

  /// Square image preview tile (editors).
  static const double imagePreview = 120;

  /// Width of a product card in horizontal strips (home sections).
  static const double productCardWidth = 160;

  /// Circular category image (home strip, categories grid).
  static const double categoryAvatar = 64;

  /// Brand logo mark beside the brand name (home app bar).
  static const double brandLogo = 40;

  /// Animated brand mark (the mother mark) centred on the splash (M01).
  static const double splashLogo = 160;
}

/// `typography` scalars. The type scale itself is the rendered Material 3
/// `textTheme` (docs/13 §4); read it from `Theme.of(context).textTheme`.
abstract final class AppTypography {
  /// Wordmark weight only.
  static const int brandWeight = 700;
}
