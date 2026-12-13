import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/features/cart/domain/cart.dart';

class MockCartRepository extends Mock implements CartRepository {}

/// A mock whose cart is empty (`GET /cart` and every quote return an empty
/// [testQuote]); mutations succeed.
MockCartRepository emptyCartRepository() {
  final repository = MockCartRepository();
  stubCart(repository, testQuote(lines: const [], promoCode: null));
  return repository;
}

/// Stubs every [repository] call: quotes answer [quote], mutations succeed.
void stubCart(MockCartRepository repository, CartQuote quote) {
  when(() => repository.getCart()).thenAnswer((_) async => quote);
  when(() => repository.quote(promoCode: any(named: 'promoCode')))
      .thenAnswer((_) async => quote);
  when(() => repository.setQuantity(any(), any())).thenAnswer((_) async {});
  when(() => repository.remove(any())).thenAnswer((_) async {});
  when(() => repository.clear()).thenAnswer((_) async {});
}

/// A mock whose cart starts empty; `SetCartItem(v, q)` makes the cart one
/// line of `v` with quantity `q` (what the next quote returns).
MockCartRepository statefulCartRepository() {
  final repository = MockCartRepository();
  var quote = testQuote(lines: const [], promoCode: null);
  when(() => repository.getCart()).thenAnswer((_) async => quote);
  when(() => repository.quote(promoCode: any(named: 'promoCode')))
      .thenAnswer((_) async => quote);
  when(() => repository.setQuantity(any(), any())).thenAnswer((call) async {
    quote = testQuote(
      lines: [
        testLine(
          variantId: call.positionalArguments[0] as String,
          quantity: call.positionalArguments[1] as int,
          maxPerOrder: 5,
        ),
      ],
    );
  });
  when(() => repository.remove(any())).thenAnswer((_) async {});
  when(() => repository.clear()).thenAnswer((_) async {});
  return repository;
}

// ---- Fixtures (shapes of the 06 §1.2 example) ----

CartLine testLine({
  String variantId = 'v-1',
  String productId = 'p-1',
  String productName = 'لبن كامل الدسم',
  String variantName = '١ لتر',
  String? imageUrl = '/api/v1/images/i-1/thumb',
  int quantity = 2,
  int unitPrice = 3500,
  int? unitSalePrice = 3200,
  int? lineSubtotal,
  LineAvailability availability = LineAvailability.available,
  int? maxPerOrder = 6,
  LineIssue? issue,
}) => CartLine(
  variantId: variantId,
  productId: productId,
  productName: productName,
  variantName: variantName,
  imageUrl: imageUrl,
  quantity: quantity,
  unitPrice: unitPrice,
  unitSalePrice: unitSalePrice,
  lineSubtotal: lineSubtotal ?? (unitSalePrice ?? unitPrice) * quantity,
  availability: availability,
  maxPerOrder: maxPerOrder,
  issue: issue,
);

/// The second line of the 06 §1.2 example (insufficient stock).
CartLine testIssueLine({int quantity = 5}) => testLine(
  variantId: 'v-2',
  productId: 'p-2',
  productName: 'جبنة بيضاء',
  variantName: '٢٥٠ جم',
  imageUrl: null,
  quantity: quantity,
  unitPrice: 4500,
  unitSalePrice: null,
  availability: LineAvailability.insufficientStock,
  maxPerOrder: null,
  issue: const LineIssue(
    code: 'cart.item_out_of_stock',
    message: 'الكمية المطلوبة غير متوفرة حالياً، قلّل الكمية',
  ),
);

const testPromotionDiscount = CartDiscount(
  source: DiscountSource.promotion,
  sourceId: 'promo-1',
  label: 'خصم ١٠٪ على الألبان',
  amount: 640,
);

const testCodeDiscount = CartDiscount(
  source: DiscountSource.promoCode,
  sourceId: 'code-1',
  label: 'كود الخصم ZEBDA10',
  amount: 576,
);

const testAppliedCode = PromoCodeResult(
  code: 'ZEBDA10',
  status: PromoCodeStatus.applied,
  message: 'تم تطبيق كود الخصم',
);

/// The 06 §1.2 example quote by default (two lines, one with an issue,
/// two discounts, an applied code, delivery 25 EGP, free from 500 EGP).
CartQuote testQuote({
  List<CartLine>? lines,
  List<CartDiscount>? discounts,
  int subtotal = 6400,
  int discountTotal = 1216,
  int deliveryFee = 2500,
  int freeDeliveryThreshold = 50000,
  int freeDeliveryRemaining = 44816,
  int total = 7684,
  int minimumOrder = 15000,
  bool meetsMinimumOrder = false,
  bool canCheckout = false,
  PromoCodeResult? promoCode = testAppliedCode,
}) {
  final quoteLines = lines ?? [testLine(), testIssueLine()];
  if (quoteLines.isEmpty) {
    return CartQuote(
      lines: const [],
      subtotal: 0,
      discounts: const [],
      discountTotal: 0,
      creditApplied: 0,
      deliveryFee: 0,
      freeDeliveryThreshold: freeDeliveryThreshold,
      freeDeliveryRemaining: freeDeliveryThreshold,
      total: 0,
      minimumOrder: minimumOrder,
      meetsMinimumOrder: false,
      canCheckout: false,
      promoCode: promoCode,
    );
  }
  return CartQuote(
    lines: quoteLines,
    subtotal: subtotal,
    discounts: discounts ?? const [testPromotionDiscount, testCodeDiscount],
    discountTotal: discountTotal,
    creditApplied: 0,
    deliveryFee: deliveryFee,
    freeDeliveryThreshold: freeDeliveryThreshold,
    freeDeliveryRemaining: freeDeliveryRemaining,
    total: total,
    minimumOrder: minimumOrder,
    meetsMinimumOrder: meetsMinimumOrder,
    canCheckout: canCheckout,
    promoCode: promoCode,
  );
}
