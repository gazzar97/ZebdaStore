import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/format/money_format.dart';
import '../../../core/ui/feedback.dart';
import '../../../core/ui/utf16_length.dart';
import '../../../core/ui/zebda_network_image.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../../cart/domain/cart.dart';
import '../../cart/presentation/cart_controller.dart';
import '../../cart/presentation/widgets/quote_totals.dart';
import '../../profile/domain/profile.dart';
import '../domain/checkout.dart';
import 'checkout_controller.dart';
import 'widgets/address_picker_sheet.dart';

/// M14 checkout (07 v1.9, cash on delivery only): the delivery address
/// (default preselected, change or add one), the payment method row, the
/// notes and the summary of a fresh quote; the bottom button places the
/// order with that quote's `total`. Every amount is the API's.
class CheckoutScreen extends ConsumerStatefulWidget {
  const CheckoutScreen({super.key});

  /// API limit of `notes` (06 §2.5), in UTF-16 code units.
  static const notesMaxLength = 300;

  @override
  ConsumerState<CheckoutScreen> createState() => _CheckoutScreenState();
}

class _CheckoutScreenState extends ConsumerState<CheckoutScreen> {
  final _notes = TextEditingController();

  CheckoutController get _notifier =>
      ref.read(checkoutControllerProvider.notifier);

  @override
  void dispose() {
    _notes.dispose();
    super.dispose();
  }

  /// Back to M09 (pushed from it), or to the cart tab when M14 was opened
  /// directly.
  void _backToCart() {
    if (context.canPop()) {
      context.pop();
    } else {
      context.go(AppRoutes.cart);
    }
  }

  /// The fresh quote cannot be checked out: M09, reloaded, explains why.
  void _leaveNotReady() {
    unawaited(ref.read(cartControllerProvider.notifier).load());
    showSnack(context, AppLocalizations.of(context).checkoutCartChanged);
    _backToCart();
  }

  Future<void> _changeAddress(CheckoutState state) async {
    final choice = await showAddressPickerSheet(
      context,
      addresses: state.addresses,
      selectedId: state.address?.id,
    );
    if (!mounted) {
      return;
    }
    switch (choice) {
      case AddressPicked(:final address):
        _notifier.selectAddress(address);
      case AddNewAddressChosen():
        await _addAddress();
      case null:
        break;
    }
  }

  /// M23 form as a child route of M14 (D13); it pops with the new address.
  Future<void> _addAddress() async {
    final created = await context.push<Address>(AppRoutes.checkoutAddressNew);
    if (created != null && mounted) {
      _notifier.selectAddress(created);
    }
  }

  /// The «retry» snackbar of a retryable failure, while it is shown.
  ScaffoldFeatureController<SnackBar, SnackBarClosedReason>? _retrySnack;

  /// Hides the «retry» snackbar (leaving M14, or confirming again), so its
  /// action never runs for a screen that is gone (C3 review suggestion 3).
  void _hideRetrySnack() {
    final snack = _retrySnack;
    if (snack != null) {
      _retrySnack = null;
      snack.close();
    }
  }

  Future<void> _confirm() async {
    // The snackbar action may outlive M14.
    if (!mounted) {
      return;
    }
    _hideRetrySnack();
    final l10n = AppLocalizations.of(context);
    try {
      final placed = await _notifier.placeOrder();
      if (placed == null || !mounted) {
        return;
      }
      // Replaces M14 (and M09 under it): back from M16 goes Home.
      context.go(AppRoutes.orderPlacedPath(placed.orderId), extra: placed);
    } on CheckoutFailure catch (failure) {
      if (!mounted) {
        return;
      }
      switch (failure) {
        case CheckoutPriceChanged(:final quote):
          await _priceChanged(quote);
        case CheckoutCartProblem(:final title):
          showSnack(context, title);
          _backToCart();
        case CheckoutAlreadyPlaced(:final title):
          showSnack(context, title);
          context.go(AppRoutes.orders);
        case CheckoutAddressInvalid():
          // Shown on the address card.
          break;
        case CheckoutOtherFailure(:final failure, :final isRetryable):
          if (isRetryable) {
            final messenger = ScaffoldMessenger.of(context)
              ..hideCurrentSnackBar();
            final snack = messenger.showSnackBar(
              SnackBar(
                key: const Key('checkout-retry-snack'),
                content: Text(failureMessage(l10n, failure)),
                action: SnackBarAction(label: l10n.retry, onPressed: _confirm),
              ),
            );
            _retrySnack = snack;
            unawaited(
              snack.closed.then((_) {
                if (identical(_retrySnack, snack)) {
                  _retrySnack = null;
                }
              }),
            );
          } else {
            showSnack(context, failureMessage(l10n, failure));
          }
      }
    }
  }

  /// `checkout.price_changed`: the summary already shows the new quote;
  /// the dialog confirms its total or goes back to the cart.
  Future<void> _priceChanged(CartQuote quote) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => _PriceChangedDialog(quote: quote),
    );
    if (!mounted) {
      return;
    }
    if (confirmed ?? false) {
      await _confirm();
    } else if (confirmed == false) {
      unawaited(_notifier.backToCart());
      _backToCart();
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    ref.listen(checkoutControllerProvider, (previous, next) {
      if (!next.isLoading && next.error is CheckoutNotReady) {
        _leaveNotReady();
      }
    });
    final checkout = ref.watch(checkoutControllerProvider);
    final state = checkout.isLoading ? null : checkout.value;

    final Widget body;
    Widget? bottom;
    if (checkout.hasError &&
        !checkout.isLoading &&
        checkout.error is! CheckoutNotReady) {
      body = ErrorRetryView(
        error: checkout.error,
        onRetry: () => ref.invalidate(checkoutControllerProvider),
      );
    } else if (state == null) {
      body = const LoadingView(key: Key('checkout-loading'));
    } else {
      body = _CheckoutContent(
        state: state,
        notes: _notes,
        onChangeAddress: () => _changeAddress(state),
        onAddAddress: _addAddress,
        onNotesChanged: _notifier.setNotes,
      );
      bottom = _ConfirmBar(state: state, onConfirm: _confirm);
    }

    return PopScope(
      // Leaving M14 takes its «retry» snackbar with it.
      onPopInvokedWithResult: (didPop, _) {
        if (didPop) {
          _hideRetrySnack();
        }
      },
      child: Scaffold(
        appBar: AppBar(title: Text(l10n.checkout)),
        body: SafeArea(child: body),
        bottomNavigationBar: bottom,
      ),
    );
  }
}

class _CheckoutContent extends StatelessWidget {
  const _CheckoutContent({
    required this.state,
    required this.notes,
    required this.onChangeAddress,
    required this.onAddAddress,
    required this.onNotesChanged,
  });

  final CheckoutState state;
  final TextEditingController notes;
  final VoidCallback onChangeAddress;
  final VoidCallback onAddAddress;
  final ValueChanged<String> onNotesChanged;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    return ListView(
      key: const Key('checkout-list'),
      padding: const EdgeInsets.all(AppSpacing.space4),
      children: [
        _AddressCard(
          state: state,
          onChange: onChangeAddress,
          onAdd: onAddAddress,
        ),
        _Section(
          title: l10n.checkoutPaymentTitle,
          child: Row(
            key: const Key('checkout-payment'),
            spacing: AppSpacing.space3,
            children: [
              Icon(
                Icons.payments_outlined,
                size: AppSizes.icon,
                color: theme.colorScheme.primary,
              ),
              Expanded(
                child: Text(
                  l10n.cashOnDelivery,
                  style: theme.textTheme.bodyLarge,
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: AppSpacing.space6),
        ValueListenableBuilder<TextEditingValue>(
          valueListenable: notes,
          builder: (context, value, _) => TextField(
            key: const Key('checkout-notes'),
            controller: notes,
            enabled: !state.isPlacing,
            // Limit and counter in UTF-16 code units, as the API.
            inputFormatters: const [
              Utf16LengthLimitingTextInputFormatter(
                CheckoutScreen.notesMaxLength,
              ),
            ],
            minLines: 1,
            maxLines: 3,
            textInputAction: TextInputAction.newline,
            decoration: withUtf16Counter(
              context,
              InputDecoration(
                labelText: l10n.checkoutNotesLabel,
                border: const OutlineInputBorder(),
              ),
              text: value.text,
              maxLength: CheckoutScreen.notesMaxLength,
            ),
            onChanged: onNotesChanged,
          ),
        ),
        _Section(
          title: l10n.checkoutSummaryTitle,
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            spacing: AppSpacing.space3,
            children: [
              ExpansionTile(
                key: const Key('checkout-lines'),
                tilePadding: EdgeInsetsDirectional.zero,
                childrenPadding: const EdgeInsetsDirectional.only(
                  bottom: AppSpacing.space2,
                ),
                title: Text(
                  l10n.orderItemCount(state.quote.lines.length),
                  style: theme.textTheme.bodyLarge,
                ),
                children: [
                  for (final line in state.quote.lines)
                    _SummaryLine(
                      key: Key('checkout-line-${line.variantId}'),
                      line: line,
                    ),
                ],
              ),
              QuoteTotals(quote: state.quote),
            ],
          ),
        ),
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

/// The delivery address with «change», or the add-address button when the
/// customer has none; the API's `errors.addressId` message under it.
class _AddressCard extends StatelessWidget {
  const _AddressCard({
    required this.state,
    required this.onChange,
    required this.onAdd,
  });

  final CheckoutState state;
  final VoidCallback onChange;
  final VoidCallback onAdd;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final address = state.address;
    final error = state.addressError;
    return Card(
      key: const Key('checkout-address'),
      margin: EdgeInsets.zero,
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.space4),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          spacing: AppSpacing.space2,
          children: [
            Row(
              children: [
                Expanded(
                  child: Semantics(
                    header: true,
                    child: Text(
                      l10n.checkoutAddressTitle,
                      style: theme.textTheme.titleMedium,
                    ),
                  ),
                ),
                if (address != null)
                  TextButton(
                    key: const Key('checkout-change-address'),
                    style: TextButton.styleFrom(
                      minimumSize: const Size(
                        AppSizes.minTouchTarget,
                        AppSizes.minTouchTarget,
                      ),
                    ),
                    onPressed: state.isPlacing ? null : onChange,
                    child: Text(l10n.checkoutChangeAddress),
                  ),
              ],
            ),
            if (address != null) ...[
              Text(
                address.label,
                key: const Key('checkout-address-label'),
                style: theme.textTheme.titleSmall,
              ),
              Text(
                l10n.addressSummary(
                  address.street,
                  address.cityArea,
                  address.governorate,
                ),
                style: theme.textTheme.bodyMedium,
              ),
            ] else
              OutlinedButton.icon(
                key: const Key('checkout-add-address'),
                style: OutlinedButton.styleFrom(
                  minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
                ),
                onPressed: state.isPlacing ? null : onAdd,
                icon: const Icon(Icons.add_location_alt_outlined),
                label: Text(l10n.checkoutAddAddress),
              ),
            if (error != null)
              Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                spacing: AppSpacing.space1,
                children: [
                  Icon(
                    Icons.error_outline,
                    size: AppSizes.iconSmall,
                    color: theme.colorScheme.error,
                  ),
                  Expanded(
                    child: Text(
                      error,
                      key: const Key('checkout-address-error'),
                      style: theme.textTheme.bodyMedium?.copyWith(
                        color: theme.colorScheme.error,
                      ),
                    ),
                  ),
                ],
              ),
          ],
        ),
      ),
    );
  }
}

/// One quote line, read-only: thumbnail, names, `qty × price charged` and
/// the line subtotal (all from the quote).
class _SummaryLine extends StatelessWidget {
  const _SummaryLine({required this.line, super.key});

  final CartLine line;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final subtotal = formatMoney(line.lineSubtotal, l10n);
    return Padding(
      padding: const EdgeInsetsDirectional.only(bottom: AppSpacing.space3),
      child: Row(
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
                    color: theme.colorScheme.onSurfaceVariant,
                  ),
                ),
                Text(
                  l10n.orderLineQuantityPrice(
                    line.quantity,
                    formatMoney(line.unitSalePrice ?? line.unitPrice, l10n),
                  ),
                  style: theme.textTheme.bodyMedium,
                ),
              ],
            ),
          ),
          Text(
            subtotal,
            semanticsLabel: l10n.lineSubtotalSemantics(subtotal),
            style: theme.textTheme.titleSmall,
          ),
        ],
      ),
    );
  }
}

/// Full-width «confirm · total» button; disabled without an address and
/// while the order is being placed.
class _ConfirmBar extends StatelessWidget {
  const _ConfirmBar({required this.state, required this.onConfirm});

  final CheckoutState state;
  final VoidCallback onConfirm;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return SafeArea(
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.space4),
        child: FilledButton(
          key: const Key('checkout-confirm'),
          style: FilledButton.styleFrom(
            minimumSize: const Size.fromHeight(AppSizes.minTouchTarget),
          ),
          onPressed: state.canPlace ? onConfirm : null,
          child: state.isPlacing
              ? const ButtonProgress()
              : Text(
                  l10n.confirmOrder(formatMoney(state.quote.total, l10n)),
                  textAlign: TextAlign.center,
                ),
        ),
      ),
    );
  }
}

/// The new total after `checkout.price_changed`: confirm it (`true`) or go
/// back to the cart (`false`).
class _PriceChangedDialog extends StatelessWidget {
  const _PriceChangedDialog({required this.quote});

  final CartQuote quote;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final style = Theme.of(context).textTheme.titleMedium;
    return AlertDialog(
      key: const Key('price-changed-dialog'),
      title: Text(l10n.priceChangedTitle),
      content: AmountRow(
        key: const Key('price-changed-total'),
        label: l10n.cartTotal,
        amount: formatMoney(quote.total, l10n),
        style: style,
      ),
      actions: [
        TextButton(
          key: const Key('price-changed-back'),
          onPressed: () => Navigator.of(context).pop(false),
          child: Text(l10n.backToCart),
        ),
        FilledButton(
          key: const Key('price-changed-confirm'),
          onPressed: () => Navigator.of(context).pop(true),
          child: Text(l10n.confirmNewTotal),
        ),
      ],
    );
  }
}
