import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../l10n/gen/app_localizations.dart';

/// Cart quantity stepper (M08, M09): «−», the quantity, «+». At quantity 1
/// the «−» becomes a delete button that removes the line. «+» is disabled
/// at [maxPerOrder] (or [fallbackMax] when the variant has no limit). The
/// app only caps the stepper; the API decides what is allowed.
class QuantityStepper extends StatelessWidget {
  const QuantityStepper({
    required this.quantity,
    required this.onChanged,
    required this.onRemove,
    this.maxPerOrder,
    this.enabled = true,
    super.key,
  });

  /// Highest quantity the API accepts for a line (06 §2.4).
  static const fallbackMax = 999;

  final int quantity;
  final int? maxPerOrder;

  /// Disables every button (an action is in flight).
  final bool enabled;
  final ValueChanged<int> onChanged;
  final VoidCallback onRemove;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final canIncrease = quantity < (maxPerOrder ?? fallbackMax);
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        if (quantity <= 1)
          IconButton(
            key: const Key('stepper-remove'),
            tooltip: l10n.removeFromCart,
            icon: const Icon(Icons.delete_outline),
            color: theme.colorScheme.error,
            onPressed: enabled ? onRemove : null,
          )
        else
          IconButton(
            key: const Key('stepper-decrease'),
            tooltip: l10n.decreaseQuantity,
            icon: const Icon(Icons.remove),
            onPressed: enabled ? () => onChanged(quantity - 1) : null,
          ),
        ConstrainedBox(
          constraints: const BoxConstraints(minWidth: AppSpacing.space8),
          child: Text(
            quantity.toString(),
            key: const Key('stepper-quantity'),
            semanticsLabel: l10n.quantityValue(quantity),
            textAlign: TextAlign.center,
            style: theme.textTheme.titleMedium,
          ),
        ),
        IconButton(
          key: const Key('stepper-increase'),
          tooltip: l10n.increaseQuantity,
          icon: const Icon(Icons.add),
          onPressed: enabled && canIncrease
              ? () => onChanged(quantity + 1)
              : null,
        ),
      ],
    );
  }
}
