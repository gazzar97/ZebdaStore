import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../app/theme/zebda_colors.dart';
import '../../../../core/format/money_format.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../domain/cart.dart';

/// Totals card of a [CartQuote] (M09, M14 summary): subtotal, each discount
/// (as a negative amount), delivery fee or "free", total. Every amount is
/// the quote's.
class QuoteTotals extends StatelessWidget {
  const QuoteTotals({required this.quote, super.key});

  final CartQuote quote;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final success = ZebdaColors.of(context).success;
    // Free only when the quote says so on both counts: a 0 fee with an
    // amount still missing (e.g. every line has an issue) is shown as 0.00.
    final freeDelivery =
        quote.deliveryFee == 0 && quote.freeDeliveryRemaining == 0;
    final body = theme.textTheme.bodyLarge;
    final total = theme.textTheme.titleMedium;
    return Card(
      key: const Key('cart-totals'),
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.space4),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          spacing: AppSpacing.space2,
          children: [
            AmountRow(
              key: const Key('cart-subtotal'),
              label: l10n.cartSubtotal,
              amount: formatMoney(quote.subtotal, l10n),
              style: body,
            ),
            for (final (index, discount) in quote.discounts.indexed)
              AmountRow(
                key: Key('cart-discount-$index'),
                label: discount.label,
                amount: formatMoney(-discount.amount, l10n),
                style: body,
                amountStyle: body?.copyWith(color: success),
              ),
            AmountRow(
              key: const Key('cart-delivery'),
              label: l10n.cartDelivery,
              amount: freeDelivery
                  ? l10n.deliveryFree
                  : formatMoney(quote.deliveryFee, l10n),
              style: body,
              amountStyle: freeDelivery ? body?.copyWith(color: success) : null,
            ),
            const Divider(height: AppSizes.borderWidth),
            AmountRow(
              key: const Key('cart-total'),
              label: l10n.cartTotal,
              amount: formatMoney(quote.total, l10n),
              style: total,
            ),
          ],
        ),
      ),
    );
  }
}

/// Label and amount on one line, read as one semantic node.
class AmountRow extends StatelessWidget {
  const AmountRow({
    required this.label,
    required this.amount,
    required this.style,
    this.amountStyle,
    super.key,
  });

  final String label;
  final String amount;
  final TextStyle? style;
  final TextStyle? amountStyle;

  @override
  Widget build(BuildContext context) => MergeSemantics(
    child: Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      spacing: AppSpacing.space4,
      children: [
        Expanded(child: Text(label, style: style)),
        Text(amount, key: const Key('amount'), style: amountStyle ?? style),
      ],
    ),
  );
}
