import '../../../core/api/generated/zebda_api_client.dart' as api;
import '../../../core/network/helpers.dart';
import '../domain/cart.dart';

/// [CartRepository] over the generated `Cart` client. DTO -> domain mapping
/// only; every amount, availability and issue is the API's.
final class ApiCartRepository implements CartRepository {
  const ApiCartRepository(this._client);

  final api.ZebdaApiClient _client;

  @override
  Future<CartQuote> getCart() =>
      guardApi(() async => cartQuoteFromDto(await _client.cart.getCart()));

  @override
  Future<CartQuote> quote({String? promoCode}) => guardApi(
    () async => cartQuoteFromDto(
      await _client.cart.quoteCart(
        // Reward credit is always requested; it has no effect until P5.
        body: api.CartQuoteRequest(promoCode: promoCode, useCredit: true),
      ),
    ),
  );

  @override
  Future<void> setQuantity(String variantId, int quantity) => guardApi(
    () => _client.cart.setCartItem(
      variantId: variantId,
      body: api.SetCartItemRequest(quantity: quantity),
    ),
  );

  @override
  Future<void> remove(String variantId) =>
      guardApi(() => _client.cart.removeCartItem(variantId: variantId));

  @override
  Future<void> clear() => guardApi(() => _client.cart.clearCart());
}

/// Maps the generated `Quote` DTO to [CartQuote] (the one mapper, also used
/// by checkout for the `quote` of a Problem Details response).
CartQuote cartQuoteFromDto(api.Quote r) {
  final promo = r.promoCode;
  return CartQuote(
    lines: List.unmodifiable(r.lines.map(_line)),
    subtotal: r.subtotal,
    discounts: List.unmodifiable(r.discounts.map(_discount)),
    discountTotal: r.discountTotal,
    creditApplied: r.creditApplied,
    deliveryFee: r.deliveryFee,
    freeDeliveryThreshold: r.freeDeliveryThreshold,
    freeDeliveryRemaining: r.freeDeliveryRemaining,
    total: r.total,
    minimumOrder: r.minimumOrder,
    meetsMinimumOrder: r.meetsMinimumOrder,
    canCheckout: r.canCheckout,
    promoCode: promo == null
        ? null
        : PromoCodeResult(
            code: promo.code,
            status: switch (promo.status) {
              api.QuotePromoCodeStatus.applied => PromoCodeStatus.applied,
              api.QuotePromoCodeStatus.invalid => PromoCodeStatus.invalid,
              api.QuotePromoCodeStatus.notApplicable =>
                PromoCodeStatus.notApplicable,
              api.QuotePromoCodeStatus.limitReached =>
                PromoCodeStatus.limitReached,
              api.QuotePromoCodeStatus.notCombinable =>
                PromoCodeStatus.notCombinable,
            },
            message: promo.message,
          ),
  );
}

CartLine _line(api.QuoteLine r) {
  final issue = r.issue;
  return CartLine(
    variantId: r.variantId,
    productId: r.productId,
    productName: r.productName,
    variantName: r.variantName,
    imageUrl: r.imageUrl,
    quantity: r.quantity,
    unitPrice: r.unitPrice,
    unitSalePrice: r.unitSalePrice,
    lineSubtotal: r.lineSubtotal,
    availability: switch (r.availability) {
      api.LineAvailability.available => LineAvailability.available,
      api.LineAvailability.lowStock => LineAvailability.lowStock,
      api.LineAvailability.insufficientStock =>
        LineAvailability.insufficientStock,
      api.LineAvailability.outOfStock => LineAvailability.outOfStock,
      api.LineAvailability.unavailable => LineAvailability.unavailable,
    },
    maxPerOrder: r.maxPerOrder,
    issue: issue == null
        ? null
        : LineIssue(code: issue.code, message: issue.message),
  );
}

CartDiscount _discount(api.QuoteDiscount r) => CartDiscount(
  source: switch (r.source) {
    api.DiscountSource.promotion => DiscountSource.promotion,
    api.DiscountSource.promoCode => DiscountSource.promoCode,
    api.DiscountSource.groupReward => DiscountSource.groupReward,
  },
  sourceId: r.sourceId,
  label: r.label,
  amount: r.amount,
);
