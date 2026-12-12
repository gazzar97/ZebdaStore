import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../core/format/money_format.dart';
import '../../../../core/ui/price_text.dart';
import '../../../../core/ui/zebda_network_image.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../domain/cart.dart';
import 'quantity_stepper.dart';

/// One M09 cart line: thumbnail, product and variant names, unit price
/// (sale price + struck list price), quantity stepper, line subtotal and
/// the line's issue message (icon + error colour) when it has one.
class CartLineTile extends StatelessWidget {
  const CartLineTile({
    required this.line,
    required this.onQuantityChanged,
    required this.onRemove,
    this.enabled = true,
    super.key,
  });

  final CartLine line;

  /// Controls are disabled while a cart action is in flight.
  final bool enabled;
  final ValueChanged<int> onQuantityChanged;
  final VoidCallback onRemove;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final colors = theme.colorScheme;
    final issue = line.issue;
    final subtotal = formatMoney(line.lineSubtotal, l10n);

    return Padding(
      padding: const EdgeInsetsDirectional.symmetric(
        horizontal: AppSpacing.space4,
        vertical: AppSpacing.space3,
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        spacing: AppSpacing.space2,
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            spacing: AppSpacing.space3,
            children: [
              ClipRRect(
                borderRadius: BorderRadius.circular(AppRadius.sm),
                child: SizedBox.square(
                  dimension: AppSizes.thumbnail,
                  child: ZebdaNetworkImage(url: line.imageUrl),
                ),
              ),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  spacing: AppSpacing.space1,
                  children: [
                    Text(
                      line.productName,
                      key: const Key('cart-line-name'),
                      style: theme.textTheme.titleSmall,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                    ),
                    Text(
                      line.variantName,
                      key: const Key('cart-line-variant'),
                      style: theme.textTheme.bodySmall?.copyWith(
                        color: colors.onSurfaceVariant,
                      ),
                    ),
                    PriceText(
                      price: line.unitPrice,
                      salePrice: line.unitSalePrice,
                    ),
                  ],
                ),
              ),
            ],
          ),
          Wrap(
            alignment: WrapAlignment.spaceBetween,
            crossAxisAlignment: WrapCrossAlignment.center,
            spacing: AppSpacing.space2,
            children: [
              QuantityStepper(
                quantity: line.quantity,
                maxPerOrder: line.maxPerOrder,
                enabled: enabled,
                onChanged: onQuantityChanged,
                onRemove: onRemove,
              ),
              Text(
                subtotal,
                key: const Key('cart-line-subtotal'),
                semanticsLabel: l10n.lineSubtotalSemantics(subtotal),
                style: theme.textTheme.titleSmall,
              ),
            ],
          ),
          if (issue != null)
            Row(
              key: const Key('cart-line-issue'),
              crossAxisAlignment: CrossAxisAlignment.start,
              spacing: AppSpacing.space2,
              children: [
                Icon(
                  Icons.error_outline,
                  size: AppSizes.iconSmall,
                  color: colors.error,
                ),
                Expanded(
                  child: Text(
                    issue.message,
                    style: theme.textTheme.bodyMedium?.copyWith(
                      color: colors.error,
                    ),
                  ),
                ),
              ],
            ),
        ],
      ),
    );
  }
}
