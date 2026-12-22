import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/app/deep_links.dart';

/// P4 C4 / AC 9: the deep-link allow-list of 06 §2.2.
void main() {
  const id = '3f2b8c1e-6a4d-4e2f-9b7a-1c5d8e9f0a12';

  group('allowed', () {
    for (final link in [
      '/orders',
      '/notifications',
      '/cart',
      '/home',
      '/orders/$id',
      '/orders/${id.toUpperCase()}',
    ]) {
      test(link, () => expect(DeepLinks.resolve(link), link));
    }
  });

  group('rejected', () {
    for (final link in <String?>[
      null,
      '',
      '/',
      'orders',
      'https://zebda.app/orders/$id',
      'zebda://orders',
      '//evil',
      '//evil/orders',
      '/orders/../admin',
      '/orders/./$id',
      '/orders/%2e%2e',
      '/orders%2F$id',
      r'/orders\' + id,
      '/orders/not-a-uuid',
      '/orders/${id.substring(1)}',
      '/orders/$id/placed',
      '/orders/',
      '/orders?x=1',
      '/orders#top',
      '/home/',
      '/admin',
      '/api/v1/orders',
      '/g/abc',
      '/checkout',
      ' /orders',
      '/ORDERS',
      // P4 C5 (C4 review suggestion 4): push payloads are untrusted; one
      // case per guard.
      'xorders/$id',
      '/orders/x/$id',
      '/ORDERS/$id',
      '/home\n',
      '/home ',
      '/orders\u2215$id',
    ]) {
      test(link ?? 'null', () => expect(DeepLinks.resolve(link), isNull));
    }
  });

  group('orderIdOf / isTab (P4 C5)', () {
    test('the id of an allowed order link only', () {
      expect(DeepLinks.orderIdOf('/orders/$id'), id);
      expect(DeepLinks.orderIdOf('/orders'), isNull);
      expect(DeepLinks.orderIdOf('/orders/$id/placed'), isNull);
      expect(DeepLinks.orderIdOf('/orders/not-a-uuid'), isNull);
      expect(DeepLinks.orderIdOf(null), isNull);
    });

    test('tabs are /home and /cart', () {
      expect(DeepLinks.isTab('/home'), isTrue);
      expect(DeepLinks.isTab('/cart'), isTrue);
      expect(DeepLinks.isTab('/orders'), isFalse);
      expect(DeepLinks.isTab('/notifications'), isFalse);
    });
  });
}
