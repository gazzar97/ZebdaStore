import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../core/format/date_format.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../domain/orders.dart';
import 'order_status_label.dart';

/// M18 status timeline (07 v1.9). Shows only what the API's `timeline`
/// says:
/// - an active or delivered order: the happy path `Pending → Confirmed →
///   Preparing → OutForDelivery → Delivered`, reached steps marked with
///   their Cairo time;
/// - a cancelled or returned order: the reached happy-path steps, then the
///   terminal step (`orderTimelineCancelled` / `orderTimelineReturned`) with
///   the customer's reason under it when the API sends one.
class OrderTimeline extends StatelessWidget {
  const OrderTimeline({required this.order, super.key});

  final OrderDetails order;

  static const happyPath = [
    OrderStatus.pending,
    OrderStatus.confirmed,
    OrderStatus.preparing,
    OrderStatus.outForDelivery,
    OrderStatus.delivered,
  ];

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final reachedAt = <OrderStatus, DateTime>{};
    for (final step in order.timeline) {
      reachedAt.putIfAbsent(step.status, () => step.at);
    }
    final terminal = switch (order.status) {
      OrderStatus.cancelled || OrderStatus.returned => order.status,
      _ => null,
    };

    final steps = <_Step>[
      for (final status in happyPath)
        if (terminal == null || reachedAt.containsKey(status))
          _Step(
            key: Key('timeline-${status.name}'),
            icon: status.icon,
            label: status.label(l10n),
            at: reachedAt[status],
          ),
      if (terminal != null)
        _Step(
          key: Key('timeline-${terminal.name}'),
          icon: terminal.icon,
          label: terminal == OrderStatus.cancelled
              ? l10n.orderTimelineCancelled
              : l10n.orderTimelineReturned,
          at: reachedAt[terminal],
          // A terminal step is reached even if the API sent no time for it.
          reached: true,
          error: true,
          note: order.cancellationReason,
        ),
    ];

    return Column(
      key: const Key('order-timeline'),
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        for (final (index, step) in steps.indexed)
          _StepTile(step: step, last: index == steps.length - 1),
      ],
    );
  }
}

final class _Step {
  const _Step({
    required this.key,
    required this.icon,
    required this.label,
    required this.at,
    bool? reached,
    this.error = false,
    this.note,
  }) : reached = reached ?? at != null;

  final Key key;
  final IconData icon;
  final String label;
  final DateTime? at;
  final bool reached;
  final bool error;
  final String? note;
}

class _StepTile extends StatelessWidget {
  const _StepTile({required this.step, required this.last});

  final _Step step;
  final bool last;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final colors = theme.colorScheme;
    final at = step.at;
    final accent = !step.reached
        ? colors.outline
        : step.error
        ? colors.error
        : colors.primary;
    final note = step.note;

    return MergeSemantics(
      key: step.key,
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        spacing: AppSpacing.space3,
        children: [
          Column(
            children: [
              Icon(
                step.reached ? step.icon : Icons.radio_button_unchecked,
                size: AppSizes.icon,
                color: accent,
              ),
              if (!last)
                SizedBox(
                  height: AppSpacing.space6,
                  child: VerticalDivider(
                    width: AppSizes.icon,
                    thickness: AppSizes.borderWidth,
                    color: colors.outlineVariant,
                  ),
                ),
            ],
          ),
          Expanded(
            child: Padding(
              padding: const EdgeInsetsDirectional.only(
                bottom: AppSpacing.space2,
              ),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    step.label,
                    style: theme.textTheme.bodyLarge?.copyWith(
                      color: step.reached
                          ? colors.onSurface
                          : colors.onSurfaceVariant,
                    ),
                  ),
                  if (at != null)
                    Text(
                      formatCairoDateTime(at),
                      key: const Key('timeline-time'),
                      style: theme.textTheme.bodySmall?.copyWith(
                        color: colors.onSurfaceVariant,
                      ),
                    )
                  else if (!step.reached)
                    Text(
                      l10n.orderTimelineStepPending,
                      style: theme.textTheme.bodySmall?.copyWith(
                        color: colors.onSurfaceVariant,
                      ),
                    ),
                  if (note != null)
                    Text(
                      note,
                      key: const Key('timeline-reason'),
                      style: theme.textTheme.bodyMedium,
                    ),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}
