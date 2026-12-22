import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/zebda_colors.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../domain/orders.dart';

/// Colours of one status role (docs/13 §3.2): a container and the colour
/// of the icon and text on it.
typedef StatusColors = ({Color container, Color onContainer});

/// Label, icon and colour role of each order status (09 A05; identical in
/// admin and app). Statuses are always icon + text, never colour alone.
extension OrderStatusLabel on OrderStatus {
  String label(AppLocalizations l10n) => switch (this) {
    OrderStatus.pending => l10n.orderStatusPending,
    OrderStatus.confirmed => l10n.orderStatusConfirmed,
    OrderStatus.preparing => l10n.orderStatusPreparing,
    OrderStatus.outForDelivery => l10n.orderStatusOutForDelivery,
    OrderStatus.delivered => l10n.orderStatusDelivered,
    OrderStatus.cancelled => l10n.orderStatusCancelled,
    OrderStatus.returned => l10n.orderStatusReturned,
    OrderStatus.unknown => l10n.orderStatusUnknown,
  };

  IconData get icon => switch (this) {
    OrderStatus.pending => Icons.schedule,
    OrderStatus.confirmed => Icons.check_circle_outline,
    OrderStatus.preparing => Icons.inventory_2,
    OrderStatus.outForDelivery => Icons.local_shipping,
    OrderStatus.delivered => Icons.check_circle,
    OrderStatus.cancelled => Icons.cancel,
    OrderStatus.returned => Icons.assignment_return,
    OrderStatus.unknown => Icons.help_outline,
  };

  /// warning (pending) · info (confirmed, preparing, on the way) · success
  /// (delivered) · error (cancelled, returned) · neutral (unknown).
  StatusColors colors(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final zebda = ZebdaColors.of(context);
    return switch (this) {
      OrderStatus.pending => (
        container: zebda.warningContainer,
        onContainer: zebda.onWarningContainer,
      ),
      OrderStatus.confirmed ||
      OrderStatus.preparing ||
      OrderStatus.outForDelivery => (
        container: zebda.infoContainer,
        onContainer: zebda.onInfoContainer,
      ),
      OrderStatus.delivered => (
        container: zebda.successContainer,
        onContainer: zebda.onSuccessContainer,
      ),
      OrderStatus.cancelled || OrderStatus.returned => (
        container: scheme.errorContainer,
        onContainer: scheme.onErrorContainer,
      ),
      OrderStatus.unknown => (
        container: scheme.surfaceContainerHighest,
        onContainer: scheme.onSurfaceVariant,
      ),
    };
  }
}
