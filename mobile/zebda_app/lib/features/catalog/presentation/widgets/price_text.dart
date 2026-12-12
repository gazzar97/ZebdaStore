import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../core/format/money_format.dart';
import '../../../../l10n/gen/app_localizations.dart';

/// A price from the API (docs/13 §10): the sale price followed by the list
/// price struck through when [salePrice] is set, else just [price]. Never
/// computes anything (no percentages).
class PriceText extends StatelessWidget {
  const PriceText({
    required this.price,
    this.salePrice,
    this.large = false,
    super.key,
  });

  /// List price in piastres.
  final int price;

  /// Active sale price in piastres, or `null`.
  final int? salePrice;

  /// Details page size (`titleLarge`) instead of the card size.
  final bool large;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final colors = theme.colorScheme;
    final mainStyle = large
        ? theme.textTheme.titleLarge
        : theme.textTheme.titleSmall;
    final wasStyle = large
        ? theme.textTheme.bodyMedium
        : theme.textTheme.bodySmall;
    final sale = salePrice;
    final shown = formatMoney(sale ?? price, l10n);

    return Wrap(
      spacing: AppSpacing.space2,
      crossAxisAlignment: WrapCrossAlignment.center,
      children: [
        Text(
          shown,
          key: const Key('price-current'),
          style: mainStyle?.copyWith(
            color: sale == null ? colors.onSurface : colors.primary,
          ),
        ),
        if (sale != null)
          Text(
            formatMoney(price, l10n),
            key: const Key('price-before'),
            semanticsLabel: l10n.priceBefore(formatMoney(price, l10n)),
            style: wasStyle?.copyWith(
              color: colors.onSurfaceVariant,
              decoration: TextDecoration.lineThrough,
            ),
          ),
      ],
    );
  }
}
