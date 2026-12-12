/// Cart domain models (06 §1.2 `Quote`, §2.4). Every amount, availability,
/// issue and flag is decided by the API's pricing engine; the app only
/// displays them. Money is integer piastres; image URLs are relative to the
/// API origin (resolved by `ZebdaNetworkImage`).
library;

/// `availability` of a cart line (06 §1.2).
enum LineAvailability {
  available,
  lowStock,
  insufficientStock,
  outOfStock,
  unavailable,
}

/// Where a discount comes from (06 §1.2).
enum DiscountSource { promotion, promoCode, groupReward }

/// Outcome of the entered promo code (06 §1.2 `promoCode.status`).
enum PromoCodeStatus {
  applied,
  invalid,
  notApplicable,
  limitReached,
  notCombinable,
}

/// Why a line is excluded from the amounts and blocks checkout. [message]
/// is Arabic and safe to show, also for codes the app does not know.
final class LineIssue {
  const LineIssue({required this.code, required this.message});

  /// E.g. `cart.item_out_of_stock`.
  final String code;
  final String message;
}

/// One line of the cart quote, in cart order.
final class CartLine {
  const CartLine({
    required this.variantId,
    required this.productId,
    required this.productName,
    required this.variantName,
    required this.quantity,
    required this.unitPrice,
    required this.lineSubtotal,
    required this.availability,
    this.imageUrl,
    this.unitSalePrice,
    this.maxPerOrder,
    this.issue,
  });

  final String variantId;
  final String productId;
  final String productName;
  final String variantName;

  /// `thumb` image URL (relative), or `null`.
  final String? imageUrl;
  final int quantity;

  /// List price, in piastres.
  final int unitPrice;

  /// Active sale price, or `null`.
  final int? unitSalePrice;

  /// As computed by the API (shown for every line).
  final int lineSubtotal;
  final LineAvailability availability;

  /// Stepper cap; `null` = no per-order limit.
  final int? maxPerOrder;

  /// `null` when the line is fine.
  final LineIssue? issue;
}

/// One applied discount, after the global cap.
final class CartDiscount {
  const CartDiscount({
    required this.source,
    required this.label,
    required this.amount,
    this.sourceId,
  });

  final DiscountSource source;

  /// Promotion / promo code / campaign id.
  final String? sourceId;

  /// Arabic, from the API (promotion name, promo-code text, …).
  final String label;

  /// Positive amount in piastres (displayed as a negative amount).
  final int amount;
}

/// The promo code sent with the quote and its outcome.
final class PromoCodeResult {
  const PromoCodeResult({
    required this.code,
    required this.status,
    required this.message,
  });

  /// Normalised by the API (upper case).
  final String code;
  final PromoCodeStatus status;

  /// Arabic, safe to show.
  final String message;
}

/// `Quote` of the personal cart (06 §1.2).
final class CartQuote {
  const CartQuote({
    required this.lines,
    required this.subtotal,
    required this.discounts,
    required this.discountTotal,
    required this.creditApplied,
    required this.deliveryFee,
    required this.freeDeliveryThreshold,
    required this.freeDeliveryRemaining,
    required this.total,
    required this.minimumOrder,
    required this.meetsMinimumOrder,
    required this.canCheckout,
    this.promoCode,
  });

  /// No session or nothing loaded yet: no lines, every amount `0`. Never
  /// shown as a quote (the cart screen shows its empty state).
  static const none = CartQuote(
    lines: [],
    subtotal: 0,
    discounts: [],
    discountTotal: 0,
    creditApplied: 0,
    deliveryFee: 0,
    freeDeliveryThreshold: 0,
    freeDeliveryRemaining: 0,
    total: 0,
    minimumOrder: 0,
    meetsMinimumOrder: false,
    canCheckout: false,
  );

  final List<CartLine> lines;
  final int subtotal;

  /// In application order.
  final List<CartDiscount> discounts;
  final int discountTotal;

  /// Reward credit used (always `0` until P5).
  final int creditApplied;
  final int deliveryFee;
  final int freeDeliveryThreshold;
  final int freeDeliveryRemaining;
  final int total;
  final int minimumOrder;
  final bool meetsMinimumOrder;
  final bool canCheckout;

  /// `null` when no code was sent.
  final PromoCodeResult? promoCode;

  bool get isEmpty => lines.isEmpty;

  /// The line of [variantId], or `null` when it is not in the cart.
  CartLine? lineFor(String variantId) {
    for (final line in lines) {
      if (line.variantId == variantId) {
        return line;
      }
    }
    return null;
  }
}

/// The personal server-side cart (06 §2.4). Every method throws
/// `ApiFailure`; mutations return nothing (`204`), callers re-quote.
abstract interface class CartRepository {
  /// `GET /cart`: quote without a promo code.
  Future<CartQuote> getCart();

  /// `POST /cart/quote` with [promoCode] (and `useCredit: true`).
  Future<CartQuote> quote({String? promoCode});

  /// `PUT /cart/items/{variantId}`: adds or updates the line (1–999).
  Future<void> setQuantity(String variantId, int quantity);

  /// `DELETE /cart/items/{variantId}`.
  Future<void> remove(String variantId);

  /// `DELETE /cart`.
  Future<void> clear();
}
