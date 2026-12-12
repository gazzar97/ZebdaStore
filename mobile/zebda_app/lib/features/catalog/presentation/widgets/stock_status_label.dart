import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../domain/catalog.dart';
import 'catalog_labels.dart';

/// Stock status as icon + text in its status colour (06 §2.3; never colour
/// alone, docs/13 §9).
class StockStatusLabel extends StatelessWidget {
  const StockStatusLabel({required this.status, this.large = false, super.key});

  final StockStatus status;

  /// Details page size (`bodyLarge`, 24 dp icon) instead of the card size.
  final bool large;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final textTheme = Theme.of(context).textTheme;
    final color = status.color(context);
    return Row(
      key: Key('stock-${status.name}'),
      mainAxisSize: MainAxisSize.min,
      children: [
        Icon(
          status.icon,
          color: color,
          size: large ? AppSizes.icon : AppSizes.iconSmall,
        ),
        const SizedBox(width: AppSpacing.space1),
        Flexible(
          child: Text(
            status.label(l10n),
            style: (large ? textTheme.bodyLarge : textTheme.labelMedium)
                ?.copyWith(color: color),
          ),
        ),
      ],
    );
  }
}
