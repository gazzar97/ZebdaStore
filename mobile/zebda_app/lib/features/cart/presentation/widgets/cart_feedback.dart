import 'package:material_ui/material_ui.dart';

import '../../../../core/ui/feedback.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../cart_controller.dart';

/// Awaits a cart [action] and shows its failure (the Problem `title`, e.g.
/// of a 409 `cart.item_out_of_stock`) in a snackbar. The controller has
/// already re-quoted the cart. Returns the outcome.
Future<CartAction> runCartAction(
  BuildContext context,
  Future<CartAction> action,
) async {
  final result = await action;
  final failure = result.failure;
  if (failure != null && context.mounted) {
    showSnack(context, failureMessage(AppLocalizations.of(context), failure));
  }
  return result;
}
