import 'package:material_ui/material_ui.dart';

import 'app_tokens.dart';

/// Semantic status colours (success, warning, info) that Material 3 has no
/// roles for (docs/13 §3.2). Registered on the theme by `AppTheme.light()`;
/// read with `ZebdaColors.of(context)`. Errors use `colorScheme.error*`.
///
/// Never signal status by colour alone: pair it with an icon and text.
@immutable
class ZebdaColors extends ThemeExtension<ZebdaColors> {
  const ZebdaColors({
    required this.success,
    required this.onSuccess,
    required this.successContainer,
    required this.onSuccessContainer,
    required this.warning,
    required this.onWarning,
    required this.warningContainer,
    required this.onWarningContainer,
    required this.info,
    required this.onInfo,
    required this.infoContainer,
    required this.onInfoContainer,
  });

  /// The light (and only) palette, from `design/tokens.json`.
  static const light = ZebdaColors(
    success: AppColors.success,
    onSuccess: AppColors.onSuccess,
    successContainer: AppColors.successContainer,
    onSuccessContainer: AppColors.onSuccessContainer,
    warning: AppColors.warning,
    onWarning: AppColors.onWarning,
    warningContainer: AppColors.warningContainer,
    onWarningContainer: AppColors.onWarningContainer,
    info: AppColors.info,
    onInfo: AppColors.onInfo,
    infoContainer: AppColors.infoContainer,
    onInfoContainer: AppColors.onInfoContainer,
  );

  final Color success;
  final Color onSuccess;
  final Color successContainer;
  final Color onSuccessContainer;
  final Color warning;
  final Color onWarning;
  final Color warningContainer;
  final Color onWarningContainer;
  final Color info;
  final Color onInfo;
  final Color infoContainer;
  final Color onInfoContainer;

  /// The extension of the nearest theme; falls back to [light] when a test
  /// or a nested theme has not registered it.
  static ZebdaColors of(BuildContext context) =>
      Theme.of(context).extension<ZebdaColors>() ?? light;

  @override
  ZebdaColors copyWith({
    Color? success,
    Color? onSuccess,
    Color? successContainer,
    Color? onSuccessContainer,
    Color? warning,
    Color? onWarning,
    Color? warningContainer,
    Color? onWarningContainer,
    Color? info,
    Color? onInfo,
    Color? infoContainer,
    Color? onInfoContainer,
  }) {
    return ZebdaColors(
      success: success ?? this.success,
      onSuccess: onSuccess ?? this.onSuccess,
      successContainer: successContainer ?? this.successContainer,
      onSuccessContainer: onSuccessContainer ?? this.onSuccessContainer,
      warning: warning ?? this.warning,
      onWarning: onWarning ?? this.onWarning,
      warningContainer: warningContainer ?? this.warningContainer,
      onWarningContainer: onWarningContainer ?? this.onWarningContainer,
      info: info ?? this.info,
      onInfo: onInfo ?? this.onInfo,
      infoContainer: infoContainer ?? this.infoContainer,
      onInfoContainer: onInfoContainer ?? this.onInfoContainer,
    );
  }

  @override
  ZebdaColors lerp(covariant ThemeExtension<ZebdaColors>? other, double t) {
    if (other is! ZebdaColors) return this;
    Color mix(Color a, Color b) => Color.lerp(a, b, t)!;
    return ZebdaColors(
      success: mix(success, other.success),
      onSuccess: mix(onSuccess, other.onSuccess),
      successContainer: mix(successContainer, other.successContainer),
      onSuccessContainer: mix(onSuccessContainer, other.onSuccessContainer),
      warning: mix(warning, other.warning),
      onWarning: mix(onWarning, other.onWarning),
      warningContainer: mix(warningContainer, other.warningContainer),
      onWarningContainer: mix(onWarningContainer, other.onWarningContainer),
      info: mix(info, other.info),
      onInfo: mix(onInfo, other.onInfo),
      infoContainer: mix(infoContainer, other.infoContainer),
      onInfoContainer: mix(onInfoContainer, other.onInfoContainer),
    );
  }

  @override
  bool operator ==(Object other) =>
      identical(this, other) ||
      other is ZebdaColors &&
          other.success == success &&
          other.onSuccess == onSuccess &&
          other.successContainer == successContainer &&
          other.onSuccessContainer == onSuccessContainer &&
          other.warning == warning &&
          other.onWarning == onWarning &&
          other.warningContainer == warningContainer &&
          other.onWarningContainer == onWarningContainer &&
          other.info == info &&
          other.onInfo == onInfo &&
          other.infoContainer == infoContainer &&
          other.onInfoContainer == onInfoContainer;

  @override
  int get hashCode => Object.hash(
    success,
    onSuccess,
    successContainer,
    onSuccessContainer,
    warning,
    onWarning,
    warningContainer,
    onWarningContainer,
    info,
    onInfo,
    infoContainer,
    onInfoContainer,
  );
}
