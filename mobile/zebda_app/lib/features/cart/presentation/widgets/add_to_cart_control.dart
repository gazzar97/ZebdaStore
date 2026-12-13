import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../../app/routes.dart';
import '../../../../app/theme/app_tokens.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../../auth/domain/auth_state.dart';
import '../../../auth/presentation/auth_controller.dart';
import '../../../auth/presentation/login_prompt.dart';
import '../cart_controller.dart';
import 'cart_feedback.dart';
import 'quantity_stepper.dart';

/// Adds [variantId] (quantity 1) through [CartController.add] and shows
/// `addedToCart` with `viewCart`, or the failure's Problem `title`
/// (M08 button and the pending add after login).
Future<void> addToCartWithFeedback(
  BuildContext context,
  WidgetRef ref,
  String variantId,
) async {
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

/// Pending add-to-cart after login (M08 opened with `?addToCart=`, D-048
/// rule 2). Call once per screen instance. Only for a customer session:
/// waits for the cart, then adds [variantId] unless it is [outOfStock] (the
/// catalog status) or already a line of the quote; a guest gets nothing.
Future<void> runPendingAddToCart(
  BuildContext context,
  WidgetRef ref, {
  required String variantId,
  required bool outOfStock,
}) async {
  if (outOfStock || !ref.read(authControllerProvider).isCustomer) {
    return;
  }
  final CartState cart;
  try {
    cart = await ref.read(cartControllerProvider.future);
  } on Object {
    // The cart could not be loaded: M08 shows the plain button.
    return;
  }
  if (!context.mounted || cart.quote.lineFor(variantId) != null) {
    return;
  }
  await addToCartWithFeedback(context, ref, variantId);
}

/// M08 cart control for the selected variant: the add-to-cart button (adds
/// quantity 1), disabled with the out-of-stock label when [outOfStock]; or,
/// when the variant is already in the cart, a [QuantityStepper] bound to
/// the cart quantity (same rules as M09). Disabled while a cart action is
/// in flight. For a guest the button opens the login prompt, returning to
/// this product with the variant to add (07 "Guest browsing").
class AddToCartControl extends ConsumerWidget {
  const AddToCartControl({
    required this.productId,
    required this.variantId,
    required this.outOfStock,
    super.key,
  });

  /// The product shown on M08 (for the return location after login).
  final String productId;

  final String variantId;

  /// The variant's stock status is `OutOfStock` (from the catalog).
  final bool outOfStock;

  void _onAdd(BuildContext context, WidgetRef ref) {
    if (!ref.read(authControllerProvider).isCustomer) {
      showLoginPrompt(
        context,
        from: AppRoutes.productPath(productId, addToCartVariantId: variantId),
      );
      return;
    }
    addToCartWithFeedback(context, ref, variantId);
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
        onPressed: outOfStock || busy ? null : () => _onAdd(context, ref),
      ),
    );
  }
}
