import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../../app/routes.dart';
import '../../../../app/theme/app_tokens.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../cart_controller.dart';
import 'cart_feedback.dart';
import 'quantity_stepper.dart';

/// M08 cart control for the selected variant: the add-to-cart button (adds
/// quantity 1), disabled with the out-of-stock label when [outOfStock]; or,
/// when the variant is already in the cart, a [QuantityStepper] bound to
/// the cart quantity (same rules as M09). Disabled while a cart action is
/// in flight.
class AddToCartControl extends ConsumerWidget {
  const AddToCartControl({
    required this.variantId,
    required this.outOfStock,
    super.key,
  });

  final String variantId;

  /// The variant's stock status is `OutOfStock` (from the catalog).
  final bool outOfStock;

  Future<void> _add(BuildContext context, WidgetRef ref) async {
    final result = await runCartAction(
      context,
      ref.read(cartControllerProvider.notifier).add(variantId),
    );
    if (!result.isSuccess || !context.mounted) {
      return;
    }
    final l10n = AppLocalizations.of(context);
    ScaffoldMessenger.of(context)
      ..hideCurrentSnackBar()
      ..showSnackBar(
        SnackBar(
          key: const Key('added-to-cart'),
          content: Text(l10n.addedToCart),
          action: SnackBarAction(
            key: const Key('added-to-cart-view'),
            label: l10n.viewCart,
            onPressed: () => context.go(AppRoutes.cart),
          ),
        ),
      );
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final cart = ref.watch(cartControllerProvider);
    final value = cart.isLoading || cart.hasError ? null : cart.value;
    final busy = cart.isLoading || (value?.isBusy ?? false);
    final line = value?.quote.lineFor(variantId);

    if (line != null) {
      final notifier = ref.read(cartControllerProvider.notifier);
      return Align(
        alignment: AlignmentDirectional.centerStart,
        child: QuantityStepper(
          key: const Key('details-stepper'),
          quantity: line.quantity,
          maxPerOrder: line.maxPerOrder,
          enabled: !busy,
          onChanged: (quantity) =>
              runCartAction(context, notifier.setQuantity(variantId, quantity)),
          onRemove: () => runCartAction(context, notifier.remove(variantId)),
        ),
      );
    }
    return Align(
      alignment: AlignmentDirectional.centerStart,
      child: FilledButton.icon(
        key: const Key('details-add-to-cart'),
        style: FilledButton.styleFrom(
          minimumSize: const Size(
            AppSizes.buttonMinWidth,
            AppSizes.minTouchTarget,
          ),
        ),
        icon: Icon(
          outOfStock
              ? Icons.remove_shopping_cart_outlined
              : Icons.add_shopping_cart,
        ),
        label: Text(outOfStock ? l10n.addToCartOutOfStock : l10n.addToCart),
        onPressed: outOfStock || busy ? null : () => _add(context, ref),
      ),
    );
  }
}
