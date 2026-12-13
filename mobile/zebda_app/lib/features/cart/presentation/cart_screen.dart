import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../app/theme/zebda_colors.dart';
import '../../../core/format/money_format.dart';
import '../../../core/ui/feedback.dart';
import '../../../core/ui/skeleton.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/cart.dart';
import 'cart_controller.dart';
import 'widgets/cart_feedback.dart';
import 'widgets/cart_line_tile.dart';

/// M09 cart (P3 scope, 07): the lines of the `Quote`, the promo code, the
/// totals, free-delivery progress and the minimum-order notice. Every
/// amount and flag comes from the API. No checkout, credit or group
/// controls until P4/P5.
class CartScreen extends ConsumerWidget {
  const CartScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final cart = ref.watch(cartControllerProvider);
    // Loading or failed = the session's first quote (after a session change
    // Riverpod still carries the previous session's value): skeleton/error.
    final value = cart.isLoading || cart.hasError ? null : cart.value;
    final notifier = ref.read(cartControllerProvider.notifier);

    final Widget body;
    if (value != null) {
      body = RefreshIndicator(
        key: const Key('cart-refresh'),
        onRefresh: () => runCartAction(context, notifier.load()),
        child: value.quote.isEmpty
            ? const _EmptyCart()
            : _CartContent(state: value),
      );
    } else if (cart.hasError && !cart.isLoading) {
      body = ErrorRetryView(error: cart.error, onRetry: notifier.load);
    } else {
      body = const _CartSkeleton();
    }

    final busy = value?.isBusy ?? false;
    return Scaffold(
      appBar: AppBar(
        title: Text(l10n.navCart),
        bottom: PreferredSize(
          preferredSize: const Size.fromHeight(AppSizes.linearProgressHeight),
          child: busy
              ? LinearProgressIndicator(
                  key: const Key('cart-busy'),
                  minHeight: AppSizes.linearProgressHeight,
                  semanticsLabel: l10n.loading,
                )
              : const SizedBox(height: AppSizes.linearProgressHeight),
        ),
      ),
      body: SafeArea(child: body),
    );
  }
}

class _CartContent extends ConsumerWidget {
  const _CartContent({required this.state});

  final CartState state;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final notifier = ref.read(cartControllerProvider.notifier);
    final quote = state.quote;
    final enabled = !state.isBusy;
    return ListView(
      key: const Key('cart-list'),
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsetsDirectional.only(bottom: AppSpacing.space6),
      children: [
        for (final line in quote.lines) ...[
          CartLineTile(
            key: Key('cart-line-${line.variantId}'),
            line: line,
            enabled: enabled,
            onQuantityChanged: (quantity) => runCartAction(
              context,
              notifier.setQuantity(line.variantId, quantity),
            ),
            onRemove: () =>
                runCartAction(context, notifier.remove(line.variantId)),
          ),
          const Divider(height: AppSizes.borderWidth),
        ],
        Padding(
          padding: const EdgeInsets.all(AppSpacing.space4),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            spacing: AppSpacing.space4,
            children: [
              _PromoCodeSection(result: quote.promoCode, enabled: enabled),
              _Totals(quote: quote),
              _FreeDelivery(quote: quote),
              if (!quote.meetsMinimumOrder) _MinimumOrder(quote: quote),
            ],
          ),
        ),
      ],
    );
  }
}

/// Promo-code field + apply button; once a code was sent, the code (LTR
/// island) with the API's message and a remove button.
class _PromoCodeSection extends ConsumerStatefulWidget {
  const _PromoCodeSection({required this.result, required this.enabled});

  final PromoCodeResult? result;
  final bool enabled;

  @override
  ConsumerState<_PromoCodeSection> createState() => _PromoCodeSectionState();
}

class _PromoCodeSectionState extends ConsumerState<_PromoCodeSection> {
  /// Upper bound of the API (06 §2.4: `promoCode` ≤ 40 chars).
  static const maxLength = 40;

  final _controller = TextEditingController();

  @override
  void initState() {
    super.initState();
    _controller.addListener(_onChanged);
  }

  void _onChanged() => setState(() {});

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  Future<void> _apply() async {
    final result = await runCartAction(
      context,
      ref.read(cartControllerProvider.notifier).applyPromo(_controller.text),
    );
    if (result.isSuccess && mounted) {
      _controller.clear();
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final result = widget.result;
    if (result != null) {
      return _PromoCodeResultRow(result: result, enabled: widget.enabled);
    }
    final canApply = widget.enabled && _controller.text.trim().isNotEmpty;
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      spacing: AppSpacing.space2,
      children: [
        Expanded(
          child: TextField(
            key: const Key('promo-field'),
            controller: _controller,
            enabled: widget.enabled,
            textDirection: TextDirection.ltr,
            textCapitalization: TextCapitalization.characters,
            textInputAction: TextInputAction.done,
            autocorrect: false,
            enableSuggestions: false,
            inputFormatters: [LengthLimitingTextInputFormatter(maxLength)],
            decoration: InputDecoration(
              labelText: l10n.promoCodeLabel,
              border: const OutlineInputBorder(),
            ),
            onSubmitted: canApply ? (_) => _apply() : null,
          ),
        ),
        FilledButton.tonal(
          key: const Key('promo-apply'),
          style: FilledButton.styleFrom(
            minimumSize: const Size(
              AppSizes.minTouchTarget,
              AppSizes.listItemHeight,
            ),
          ),
          onPressed: canApply ? _apply : null,
          child: Text(l10n.applyPromoCode),
        ),
      ],
    );
  }
}

class _PromoCodeResultRow extends ConsumerWidget {
  const _PromoCodeResultRow({required this.result, required this.enabled});

  final PromoCodeResult result;
  final bool enabled;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final applied = result.status == PromoCodeStatus.applied;
    final color = applied
        ? ZebdaColors.of(context).success
        : theme.colorScheme.error;
    return Row(
      key: const Key('promo-result'),
      spacing: AppSpacing.space2,
      children: [
        Expanded(
          child: Semantics(
            label: l10n.promoCodeSemantics(result.code, result.message),
            excludeSemantics: true,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              spacing: AppSpacing.space1,
              children: [
                Text(
                  result.code,
                  key: const Key('promo-code'),
                  textDirection: TextDirection.ltr,
                  style: theme.textTheme.titleMedium,
                ),
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  spacing: AppSpacing.space1,
                  children: [
                    Icon(
                      applied
                          ? Icons.check_circle_outline
                          : Icons.error_outline,
                      size: AppSizes.iconSmall,
                      color: color,
                    ),
                    Expanded(
                      child: Text(
                        result.message,
                        key: const Key('promo-message'),
                        style: theme.textTheme.bodyMedium?.copyWith(
                          color: color,
                        ),
                      ),
                    ),
                  ],
                ),
              ],
            ),
          ),
        ),
        TextButton(
          key: const Key('promo-remove'),
          style: TextButton.styleFrom(
            minimumSize: const Size(
              AppSizes.minTouchTarget,
              AppSizes.minTouchTarget,
            ),
          ),
          onPressed: enabled
              ? () => runCartAction(
                  context,
                  ref.read(cartControllerProvider.notifier).removePromo(),
                )
              : null,
          child: Text(l10n.removePromoCode),
        ),
      ],
    );
  }
}

/// Subtotal, each discount (as a negative amount), delivery fee or
/// "free", total.
class _Totals extends StatelessWidget {
  const _Totals({required this.quote});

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
            _AmountRow(
              key: const Key('cart-subtotal'),
              label: l10n.cartSubtotal,
              amount: formatMoney(quote.subtotal, l10n),
              style: body,
            ),
            for (final (index, discount) in quote.discounts.indexed)
              _AmountRow(
                key: Key('cart-discount-$index'),
                label: discount.label,
                amount: formatMoney(-discount.amount, l10n),
                style: body,
                amountStyle: body?.copyWith(color: success),
              ),
            _AmountRow(
              key: const Key('cart-delivery'),
              label: l10n.cartDelivery,
              amount: freeDelivery
                  ? l10n.deliveryFree
                  : formatMoney(quote.deliveryFee, l10n),
              style: body,
              amountStyle: freeDelivery ? body?.copyWith(color: success) : null,
            ),
            const Divider(height: AppSizes.borderWidth),
            _AmountRow(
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

class _AmountRow extends StatelessWidget {
  const _AmountRow({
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

/// "Add X for free delivery" + progress, or "delivery is free". The progress
/// value is the display ratio of the quote's own numbers (spec P3 B §3).
class _FreeDelivery extends StatelessWidget {
  const _FreeDelivery({required this.quote});

  final CartQuote quote;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final threshold = quote.freeDeliveryThreshold;
    final remaining = quote.freeDeliveryRemaining;
    if (threshold > 0 && remaining > 0) {
      final text = l10n.freeDeliveryRemaining(formatMoney(remaining, l10n));
      return Column(
        key: const Key('free-delivery-progress'),
        crossAxisAlignment: CrossAxisAlignment.stretch,
        spacing: AppSpacing.space2,
        children: [
          Text(text, style: theme.textTheme.bodyMedium),
          ClipRRect(
            borderRadius: BorderRadius.circular(AppRadius.full),
            child: LinearProgressIndicator(
              key: const Key('free-delivery-bar'),
              value: ((threshold - remaining) / threshold).clamp(0, 1),
              minHeight: AppSizes.linearProgressHeight,
              semanticsLabel: text,
            ),
          ),
        ],
      );
    }
    if (quote.deliveryFee != 0) {
      return const SizedBox.shrink();
    }
    final success = ZebdaColors.of(context).success;
    return Row(
      key: const Key('free-delivery-reached'),
      spacing: AppSpacing.space2,
      children: [
        Icon(
          Icons.local_shipping_outlined,
          size: AppSizes.icon,
          color: success,
        ),
        Expanded(
          child: Text(
            l10n.freeDeliveryReached,
            style: theme.textTheme.bodyMedium?.copyWith(color: success),
          ),
        ),
      ],
    );
  }
}

class _MinimumOrder extends StatelessWidget {
  const _MinimumOrder({required this.quote});

  final CartQuote quote;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final info = ZebdaColors.of(context).info;
    return Row(
      key: const Key('minimum-order'),
      crossAxisAlignment: CrossAxisAlignment.start,
      spacing: AppSpacing.space2,
      children: [
        Icon(Icons.info_outline, size: AppSizes.icon, color: info),
        Expanded(
          child: Text(
            l10n.minimumOrderNotice(formatMoney(quote.minimumOrder, l10n)),
            style: theme.textTheme.bodyMedium?.copyWith(color: info),
          ),
        ),
      ],
    );
  }
}

class _EmptyCart extends StatelessWidget {
  const _EmptyCart();

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return LayoutBuilder(
      // Scrollable so pull-to-refresh also works on the empty state.
      builder: (context, constraints) => SingleChildScrollView(
        physics: const AlwaysScrollableScrollPhysics(),
        child: ConstrainedBox(
          constraints: BoxConstraints(minHeight: constraints.maxHeight),
          child: Center(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.space6),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                spacing: AppSpacing.space4,
                children: [
                  Icon(
                    Icons.shopping_cart_outlined,
                    size: AppSizes.categoryAvatar,
                    color: Theme.of(context).colorScheme.onSurfaceVariant,
                  ),
                  Text(
                    l10n.cartEmpty,
                    key: const Key('cart-empty'),
                    style: Theme.of(context).textTheme.titleMedium,
                    textAlign: TextAlign.center,
                  ),
                  FilledButton(
                    key: const Key('cart-browse'),
                    style: FilledButton.styleFrom(
                      minimumSize: const Size(
                        AppSizes.buttonMinWidth,
                        AppSizes.minTouchTarget,
                      ),
                    ),
                    onPressed: () => context.go(AppRoutes.home),
                    child: Text(l10n.browseProducts),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _CartSkeleton extends StatelessWidget {
  const _CartSkeleton();

  @override
  Widget build(BuildContext context) => SkeletonScope(
    key: const Key('cart-loading'),
    child: ListView(
      physics: const NeverScrollableScrollPhysics(),
      padding: const EdgeInsets.all(AppSpacing.space4),
      children: [
        for (var i = 0; i < 3; i++)
          const Padding(
            padding: EdgeInsets.only(bottom: AppSpacing.space4),
            child: Row(
              spacing: AppSpacing.space3,
              children: [
                SkeletonBox(
                  width: AppSizes.thumbnail,
                  height: AppSizes.thumbnail,
                  radius: AppRadius.sm,
                ),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    spacing: AppSpacing.space2,
                    children: [
                      SkeletonBox(
                        width: AppSizes.productCardWidth,
                        height: AppSpacing.space4,
                      ),
                      SkeletonBox(
                        width: AppSizes.buttonMinWidth,
                        height: AppSpacing.space4,
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
      ],
    ),
  );
}
