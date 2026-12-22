import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/features/checkout/domain/checkout.dart';

/// P4 C3: equal bodies may share an `Idempotency-Key`, so equality covers
/// every member of the `POST /orders` body.
void main() {
  const input = PlaceOrderInput(
    addressId: 'a-1',
    expectedTotal: 7684,
    promoCode: 'ZEBDA10',
    notes: 'n',
  );

  test('equal bodies are equal, with equal hash codes', () {
    const same = PlaceOrderInput(
      addressId: 'a-1',
      expectedTotal: 7684,
      promoCode: 'ZEBDA10',
      notes: 'n',
    );
    expect(same, input);
    expect(same.hashCode, input.hashCode);
  });

  test('any changed member makes another body', () {
    for (final other in const [
      PlaceOrderInput(
        addressId: 'a-2',
        expectedTotal: 7684,
        promoCode: 'ZEBDA10',
        notes: 'n',
      ),
      PlaceOrderInput(
        addressId: 'a-1',
        expectedTotal: 8000,
        promoCode: 'ZEBDA10',
        notes: 'n',
      ),
      PlaceOrderInput(addressId: 'a-1', expectedTotal: 7684, notes: 'n'),
      PlaceOrderInput(
        addressId: 'a-1',
        expectedTotal: 7684,
        promoCode: 'ZEBDA10',
      ),
    ]) {
      expect(other, isNot(input));
    }
  });
}
