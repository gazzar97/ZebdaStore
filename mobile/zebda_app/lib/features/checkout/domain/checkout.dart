/// Checkout domain (06 §2.5 `POST /orders`, cash on delivery). The API
/// decides every amount, check and outcome; the app sends the `total` of
/// the quote it shows as `expectedTotal` and maps the answer.
library;

import '../../../core/network/api_failure.dart';
import '../../cart/domain/cart.dart';

/// The body of one `POST /orders` attempt. Equal inputs may share an
/// `Idempotency-Key` (a retry); any change needs a new key.
final class PlaceOrderInput {
  const PlaceOrderInput({
    required this.addressId,
    required this.expectedTotal,
    this.promoCode,
    this.notes,
  });

  final String addressId;

  /// The `total` of the quote on screen, never computed by the app.
  final int expectedTotal;

  /// The cart's promo code, or `null`.
  final String? promoCode;

  /// Trimmed notes, or `null` when empty.
  final String? notes;

  @override
  bool operator ==(Object other) =>
      other is PlaceOrderInput &&
      other.addressId == addressId &&
      other.expectedTotal == expectedTotal &&
      other.promoCode == promoCode &&
      other.notes == notes;

  @override
  int get hashCode => Object.hash(addressId, expectedTotal, promoCode, notes);
}

/// `201 PlaceOrderResponse`: what M16 shows.
final class PlacedOrder {
  const PlacedOrder({
    required this.orderId,
    required this.orderNumber,
    required this.total,
  });

  final String orderId;
  final String orderNumber;

  /// Amount to pay in cash on delivery, in piastres.
  final int total;
}

/// Why `POST /orders` did not place the order (06 §1.1).
sealed class CheckoutFailure implements Exception {
  const CheckoutFailure();
}

/// `409 checkout.price_changed` with a usable `quote`: the new totals.
final class CheckoutPriceChanged extends CheckoutFailure {
  const CheckoutPriceChanged(this.quote);

  final CartQuote quote;
}

/// A cart-side problem (06 §1.1 codes marked Q: issues, stock, minimum
/// order, promo code; also `price_changed` without a usable quote). The
/// customer goes back to the cart.
final class CheckoutCartProblem extends CheckoutFailure {
  const CheckoutCartProblem({
    required this.code,
    required this.title,
    this.quote,
  });

  final String code;

  /// Arabic, from the API.
  final String title;

  /// The problem's fresh quote, or `null` when missing or unusable.
  final CartQuote? quote;
}

/// The order was most likely placed already (`checkout.cart_empty`,
/// `common.idempotency_in_progress`): the customer goes to M17.
final class CheckoutAlreadyPlaced extends CheckoutFailure {
  const CheckoutAlreadyPlaced({required this.code, required this.title});

  final String code;

  /// Arabic, from the API.
  final String title;
}

/// `400` with `errors.addressId`: shown on the address card.
final class CheckoutAddressInvalid extends CheckoutFailure {
  const CheckoutAddressInvalid(this.message);

  /// Arabic, from the API.
  final String message;
}

/// Anything else (network, `429`, `5xx`, session end, …).
final class CheckoutOtherFailure extends CheckoutFailure {
  const CheckoutOtherFailure(this.failure);

  final ApiFailure failure;

  /// A retry of the same body may reuse the `Idempotency-Key`: no answer
  /// was received, or the server failed (`5xx` answers are not stored, 06
  /// §1). Any other answer is final for its key.
  bool get isRetryable => switch (failure) {
    NetworkFailure() => true,
    ApiProblem(:final status) => status >= 500,
    UnexpectedFailure(:final status) => status != null && status >= 500,
  };
}

/// `POST /orders` (06 §2.5).
abstract interface class CheckoutRepository {
  /// Places the order from the personal cart. Throws [CheckoutFailure]
  /// only.
  Future<PlacedOrder> placeOrder(
    PlaceOrderInput input, {
    required String idempotencyKey,
  });
}
