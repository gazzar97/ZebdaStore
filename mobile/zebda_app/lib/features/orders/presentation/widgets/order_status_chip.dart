import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../domain/orders.dart';
import 'order_status_label.dart';

/// Order status chip: icon + text on the status role's container colour
/// (M17 cards, M18 header). Not interactive.
class OrderStatusChip extends StatelessWidget {
  const OrderStatusChip({required this.status, super.key});

  final OrderStatus status;

  @override
  Widget build(BuildContext context) {
    final colors = status.colors(context);
    final label = status.label(AppLocalizations.of(context));
    return Container(
      key: Key('order-status-${status.name}'),
      padding: const EdgeInsetsDirectional.symmetric(
        horizontal: AppSpacing.space2,
        vertical: AppSpacing.space1,
      ),
      decoration: BoxDecoration(
        color: colors.container,
        borderRadius: BorderRadius.circular(AppRadius.sm),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        spacing: AppSpacing.space1,
        children: [
          Icon(
            status.icon,
            size: AppSizes.iconSmall,
            color: colors.onContainer,
          ),
          Flexible(
            child: Text(
              label,
              style: Theme.of(context).textTheme.labelLarge
                  ?.copyWith(color: colors.onContainer),
            ),
          ),
        ],
      ),
    );
  }
}
