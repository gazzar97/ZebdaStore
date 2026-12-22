import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../app/theme/zebda_colors.dart';
import '../../../core/format/date_format.dart';
import '../../../core/format/money_format.dart';
import '../../../core/network/api_failure.dart';
import '../../../core/ui/feedback.dart';
import '../../../core/ui/zebda_network_image.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/orders.dart';
import 'order_details_controller.dart';
import 'widgets/cancel_order_sheet.dart';
import 'widgets/order_status_chip.dart';
import 'widgets/order_timeline.dart';

/// M18 order details (07 v1.9): status header, timeline, items, discounts
/// (negative amounts), totals (`orderAmountDue` = total), address,
/// notes and `cancelOrder` when the API allows it. Pull-to-refresh; a
/// `404` shows a not-found state. Every value is the API's.
class OrderDetailsScreen extends ConsumerStatefulWidget {
  const OrderDetailsScreen({required this.orderId, super.key});

  final String orderId;

  /// Problem code when the order can no longer be cancelled (06 §2.5).
  static const cannotCancelCode = 'order.cannot_cancel';

  @override
  ConsumerState<OrderDetailsScreen> createState() => _OrderDetailsScreenState();
}

class _OrderDetailsScreenState extends ConsumerState<OrderDetailsScreen> {
  bool _cancelling = false;

  OrderDetailsControllerProvider get _provider =>
      orderDetailsControllerProvider(widget.orderId);

  Future<void> _reload() async {
    try {
      await ref.read(_provider.notifier).reload();
    } on Object {
      // The error state (with retry) replaces the details.
    }
  }

  Future<void> _cancel() async {
    final reason = await showCancelOrderSheet(context);
    if (reason == null || !mounted) {
      return;
    }
    final l10n = AppLocalizations.of(context);
    setState(() => _cancelling = true);
    try {
      await ref.read(_provider.notifier).cancel(reason);
      if (mounted) {
        showSnack(context, l10n.orderCancelledSnack);
      }
    } on ApiFailure catch (failure) {
      if (!mounted) {
        return;
      }
      showSnack(context, failureMessage(l10n, failure));
      if (problemCode(failure) == OrderDetailsScreen.cannotCancelCode) {
        // The status moved on meanwhile: show what the API has now.
        await _reload();
      }
    } finally {
      if (mounted) {
        setState(() => _cancelling = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final details = ref.watch(_provider);
    final order = details.value;

    final Widget body;
    if (details.hasError && !details.isLoading) {
      final error = details.error;
      body = error is ApiProblem && error.status == 404
          ? const _NotFound()
          : ErrorRetryView(
              error: error,
              onRetry: () => ref.invalidate(_provider),
            );
    } else if (order == null || (details.isLoading && !details.isRefreshing)) {
      body = const LoadingView(key: Key('order-loading'));
    } else {
      body = RefreshIndicator(
        onRefresh: _reload,
        child: ListView(
          key: const Key('order-details'),
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(AppSpacing.space4),
          children: [
            _Header(order: order),
            _Section(
              title: l10n.orderTimelineTitle,
              child: OrderTimeline(order: order),
            ),
            _Section(
              title: l10n.orderItemsTitle,
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                spacing: AppSpacing.space3,
                children: [
                  for (final (index, line) in order.items.indexed)
                    _LineTile(key: Key('order-line-$index'), line: line),
                ],
              ),
            ),
            const SizedBox(height: AppSpacing.space4),
            _Totals(order: order),
            _Section(
              title: l10n.orderAddressTitle,
              child: _AddressText(address: order.deliveryAddress),
            ),
            if (order.notes case final notes? when notes.trim().isNotEmpty)
              _Section(
                title: l10n.orderNotesTitle,
                child: Text(
                  notes,
                  key: const Key('order-notes'),
                  style: Theme.of(context).textTheme.bodyMedium,
                ),
              ),
            if (order.canCancel) ...[
              const SizedBox(height: AppSpacing.space6),
              _CancelButton(
                busy: _cancelling,
                onPressed: _cancelling ? null : _cancel,
              ),
            ],
          ],
        ),
      );
    }

    return Scaffold(
      appBar: AppBar(title: Text(l10n.orderDetailsTitle)),
      body: SafeArea(child: body),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.order});

  final OrderDetails order;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    // The order number is an LTR island inside the Arabic sentence.
    final number =
        '$leftToRightIsolate${order.orderNumber}'
        '$popDirectionalIsolate';
    return Column(
      key: const Key('order-header'),
      crossAxisAlignment: CrossAxisAlignment.start,
      spacing: AppSpacing.space2,
      children: [
        Text(
          l10n.orderNumberLabel(number),
          key: const Key('order-header-number'),
          style: theme.textTheme.titleLarge,
        ),
        Text(
          l10n.orderPlacedOn(formatCairoDate(order.placedAt)),
          key: const Key('order-header-date'),
          style: theme.textTheme.bodyMedium?.copyWith(
            color: theme.colorScheme.onSurfaceVariant,
          ),
        ),
        OrderStatusChip(status: order.status),
      ],
    );
  }
}

class _Section extends StatelessWidget {
  const _Section({required this.title, required this.child});

  final String title;
  final Widget child;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsetsDirectional.only(top: AppSpacing.space6),
    child: Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      spacing: AppSpacing.space3,
      children: [
        Semantics(
          header: true,
          child: Text(title, style: Theme.of(context).textTheme.titleMedium),
        ),
        child,
      ],
    ),
  );
}

/// Thumbnail, names, `qty × unit price` (sale price + struck list price
/// when the line was on sale, 13 §10) and the line subtotal.
class _LineTile extends StatelessWidget {
  const _LineTile({required this.line, super.key});

  final OrderLine line;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final colors = theme.colorScheme;
    final sale = line.unitSalePrice;
    final subtotal = formatMoney(line.lineSubtotal, l10n);
    return Row(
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
              Text(line.productName, style: theme.textTheme.titleSmall),
              Text(
                line.variantName,
                style: theme.textTheme.bodySmall?.copyWith(
                  color: colors.onSurfaceVariant,
                ),
              ),
              Wrap(
                spacing: AppSpacing.space2,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  Text(
                    l10n.orderLineQuantityPrice(
                      line.quantity,
                      formatMoney(sale ?? line.unitPrice, l10n),
                    ),
                    key: const Key('order-line-price'),
                    style: theme.textTheme.bodyMedium?.copyWith(
                      color: sale == null ? colors.onSurface : colors.primary,
                    ),
                  ),
                  if (sale != null)
                    Text(
                      formatMoney(line.unitPrice, l10n),
                      key: const Key('order-line-price-before'),
                      semanticsLabel: l10n.priceBefore(
                        formatMoney(line.unitPrice, l10n),
                      ),
                      style: theme.textTheme.bodySmall?.copyWith(
                        color: colors.onSurfaceVariant,
                        decoration: TextDecoration.lineThrough,
                      ),
                    ),
                ],
              ),
              Text(
                subtotal,
                key: const Key('order-line-subtotal'),
                semanticsLabel: l10n.lineSubtotalSemantics(subtotal),
                style: theme.textTheme.titleSmall,
              ),
            ],
          ),
        ),
      ],
    );
  }
}

/// `cartSubtotal`, each discount as a negative amount, `cartDelivery`
/// (`deliveryFree` at 0) and `orderAmountDue` (the order total).
class _Totals extends StatelessWidget {
  const _Totals({required this.order});

  final OrderDetails order;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final success = ZebdaColors.of(context).success;
    final body = theme.textTheme.bodyLarge;
    final freeDelivery = order.deliveryFee == 0;
    return Card(
      key: const Key('order-totals'),
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.space4),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          spacing: AppSpacing.space2,
          children: [
            _AmountRow(
              key: const Key('order-subtotal'),
              label: l10n.cartSubtotal,
              amount: formatMoney(order.subtotal, l10n),
              style: body,
            ),
            for (final (index, discount) in order.discounts.indexed)
              _AmountRow(
                key: Key('order-discount-$index'),
                label: discount.label,
                amount: formatMoney(-discount.amount, l10n),
                style: body,
                amountStyle: body?.copyWith(color: success),
              ),
            _AmountRow(
              key: const Key('order-delivery'),
              label: l10n.cartDelivery,
              amount: freeDelivery
                  ? l10n.deliveryFree
                  : formatMoney(order.deliveryFee, l10n),
              style: body,
              amountStyle: freeDelivery ? body?.copyWith(color: success) : null,
            ),
            const Divider(height: AppSizes.borderWidth),
            _AmountRow(
              key: const Key('order-total'),
              label: l10n.orderAmountDue,
              amount: formatMoney(order.total, l10n),
              style: theme.textTheme.titleMedium,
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

/// The address snapshot; missing parts are skipped.
class _AddressText extends StatelessWidget {
  const _AddressText({required this.address});

  final OrderAddress address;

  /// Arabic comma + space between address parts.
  static const _separator = '\u060C ';

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    String? part(String? value, String Function(String) format) =>
        value == null || value.trim().isEmpty ? null : format(value.trim());
    final street = [
      part(address.street, (v) => v),
      part(address.building, l10n.orderAddressBuilding),
      part(address.floor, l10n.orderAddressFloor),
      part(address.apartment, l10n.orderAddressApartment),
    ].nonNulls.join(_separator);
    final landmark = part(address.landmark, (v) => v);
    return Column(
      key: const Key('order-address'),
      crossAxisAlignment: CrossAxisAlignment.start,
      spacing: AppSpacing.space1,
      children: [
        Text(address.label, style: theme.textTheme.titleSmall),
        if (street.isNotEmpty)
          Text(
            street,
            key: const Key('order-address-street'),
            style: theme.textTheme.bodyMedium,
          ),
        Text(
          [address.cityArea, address.governorate].join(_separator),
          style: theme.textTheme.bodyMedium,
        ),
        if (landmark != null)
          Text(
            landmark,
            key: const Key('order-address-landmark'),
            style: theme.textTheme.bodySmall?.copyWith(
              color: theme.colorScheme.onSurfaceVariant,
            ),
          ),
      ],
    );
  }
}

class _CancelButton extends StatelessWidget {
  const _CancelButton({required this.busy, required this.onPressed});

  final bool busy;
  final VoidCallback? onPressed;

  @override
  Widget build(BuildContext context) {
    final colors = Theme.of(context).colorScheme;
    return OutlinedButton(
      key: const Key('order-cancel'),
      style: OutlinedButton.styleFrom(
        foregroundColor: colors.error,
        side: BorderSide(color: colors.error),
        minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
      ),
      onPressed: onPressed,
      child: busy
          ? const ButtonProgress()
          : Text(AppLocalizations.of(context).cancelOrder),
    );
  }
}

class _NotFound extends StatelessWidget {
  const _NotFound();

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.space6),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          spacing: AppSpacing.space4,
          children: [
            Text(
              l10n.orderNotFound,
              key: const Key('order-not-found'),
              style: Theme.of(context).textTheme.titleMedium,
              textAlign: TextAlign.center,
            ),
            OutlinedButton(
              key: const Key('order-not-found-orders'),
              style: OutlinedButton.styleFrom(
                minimumSize: const Size(
                  AppSizes.buttonMinWidth,
                  AppSizes.minTouchTarget,
                ),
              ),
              onPressed: () => context.go(AppRoutes.orders),
              child: Text(l10n.myOrders),
            ),
          ],
        ),
      ),
    );
  }
}
