import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/state/no_retry.dart';
import '../domain/orders.dart';
import 'orders_list_controller.dart';
import 'orders_providers.dart';

part 'order_details_controller.g.dart';

/// M18 for one order. Auto-disposed: opening M18 always loads fresh.
@Riverpod(retry: noRetry)
class OrderDetailsController extends _$OrderDetailsController {
  @override
  Future<OrderDetails> build(String orderId) =>
      ref.watch(ordersRepositoryProvider).get(orderId);

  /// Reloads (pull-to-refresh, after a cancel attempt, push in C5); throws
  /// `ApiFailure` on failure (the error state replaces the details).
  Future<void> reload() async {
    ref.invalidateSelf();
    await future;
  }

  /// `POST /orders/{id}/cancel` with [reason], then reloads. Throws only
  /// the cancel's `ApiFailure` (e.g. `409 order.cannot_cancel`); the
  /// caller shows it and calls [reload]. A failed reload after a successful
  /// cancel shows the error state instead.
  ///
  /// Only after a successful cancel, M17 (still mounted under M18) is
  /// invalidated so its card shows the new status on the way back.
  Future<void> cancel(String reason) async {
    await ref.read(ordersRepositoryProvider).cancel(orderId, reason);
    if (!ref.mounted) {
      return;
    }
    ref.invalidate(ordersListControllerProvider);
    try {
      await reload();
    } on Object {
      // The error state (with retry) replaces the details.
    }
  }
}
