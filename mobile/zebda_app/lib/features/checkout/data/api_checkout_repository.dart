import '../../../core/api/generated/zebda_api_client.dart' as api;
import '../../../core/network/api_failure.dart';
import '../../../core/network/helpers.dart';
import '../../cart/data/api_cart_repository.dart';
import '../../cart/domain/cart.dart';
import '../domain/checkout.dart';

/// [CheckoutRepository] over the generated `Orders` client: maps the
/// request, the `201` answer and the Problem Details codes of 06 §1.1.
/// The `quote` member of a checkout problem is read from
/// `ApiProblem.extensions` (no `CheckoutProblem` DTO is generated).
final class ApiCheckoutRepository implements CheckoutRepository {
  const ApiCheckoutRepository(this._client);

  final api.ZebdaApiClient _client;

  static const priceChangedCode = 'checkout.price_changed';

  /// Codes that send the customer back to the cart (06 §1.1, marked Q).
  static const cartProblemCodes = {
    'checkout.cart_has_issues',
    'checkout.insufficient_stock',
    'checkout.below_minimum_order',
  };

  /// `pricing.promo_invalid`, `_not_applicable`, `_limit_reached`,
  /// `_not_combinable`.
  static const promoCodePrefix = 'pricing.promo_';

  /// The order was most likely placed already (D7).
  static const alreadyPlacedCodes = {
    'checkout.cart_empty',
    'common.idempotency_in_progress',
  };

  static const addressIdField = 'addressId';

  @override
  Future<PlacedOrder> placeOrder(
    PlaceOrderInput input, {
    required String idempotencyKey,
  }) async {
    try {
      final r = await guardApi(
        () => _client.orders.placeOrder(
          idempotencyKey: idempotencyKey,
          body: api.PlaceOrderRequest(
            addressId: input.addressId,
            promoCode: input.promoCode,
            // Reward credit is always requested; it has no effect until P5.
            useCredit: true,
            notes: input.notes,
            expectedTotal: input.expectedTotal,
          ),
        ),
      );
      return PlacedOrder(
        orderId: r.orderId,
        orderNumber: r.orderNumber,
        total: r.total,
      );
    } on ApiProblem catch (problem) {
      throw _fromProblem(problem);
    } on ApiFailure catch (failure) {
      throw CheckoutOtherFailure(failure);
    }
  }

  static CheckoutFailure _fromProblem(ApiProblem problem) {
    final code = problem.code;
    if (code == priceChangedCode) {
      final quote = problemQuote(problem);
      // Without a usable quote there is no new total to confirm: handled
      // like the other cart problems (back to the cart).
      return quote == null
          ? CheckoutCartProblem(code: code, title: problem.title)
          : CheckoutPriceChanged(quote);
    }
    if (cartProblemCodes.contains(code) || code.startsWith(promoCodePrefix)) {
      return CheckoutCartProblem(
        code: code,
        title: problem.title,
        quote: problemQuote(problem),
      );
    }
    if (alreadyPlacedCodes.contains(code)) {
      return CheckoutAlreadyPlaced(code: code, title: problem.title);
    }
    final addressErrors = problem.errors[addressIdField];
    if (problem.status == 400 &&
        addressErrors != null &&
        addressErrors.isNotEmpty) {
      return CheckoutAddressInvalid(addressErrors.join('\n'));
    }
    return CheckoutOtherFailure(problem);
  }

  /// The `quote` extension member as a [CartQuote], or `null` when it is
  /// missing, not a JSON object or not a valid `Quote` (untrusted input).
  static CartQuote? problemQuote(ApiProblem problem) {
    final raw = problem.extensions['quote'];
    if (raw is! Map<String, Object?>) {
      return null;
    }
    try {
      return cartQuoteFromDto(api.Quote.fromJson(raw));
    } on Object {
      return null;
    }
  }
}
