import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart'
    show ZebdaApiClient;
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/features/checkout/data/api_checkout_repository.dart';
import 'package:zebda_app/features/checkout/domain/checkout.dart';

import '../../support/fakes.dart';

/// P4 C3 / AC 5: `POST /orders` request (body, `Idempotency-Key`), the
/// `201` mapping and the 06 §1.1 problem codes, incl. the untrusted
/// `quote` extension member, over a fake HTTP adapter.
final _base = Uri.parse('http://localhost:5080');

const _key = '3f2b8c1e-6a4d-4e2f-9b7a-1c5d8e9f0a12';

const _input = PlaceOrderInput(
  addressId: 'a-1',
  expectedTotal: 7684,
  promoCode: 'ZEBDA10',
  notes: 'الدور التالت',
);

Map<String, Object?> _quoteJson({int total = 8000}) => {
  'lines': [
    {
      'variantId': 'v-1',
      'productId': 'p-1',
      'productName': 'لبن',
      'variantName': '١ لتر',
      'imageUrl': null,
      'quantity': 2,
      'unitPrice': 4000,
      'unitSalePrice': null,
      'lineSubtotal': 8000,
      'availability': 'Available',
      'maxPerOrder': null,
      'issue': null,
    },
  ],
  'subtotal': 8000,
  'discounts': <Object>[],
  'discountTotal': 0,
  'creditApplied': 0,
  'creditAvailable': 0,
  'deliveryFee': 0,
  'freeDeliveryThreshold': 50000,
  'freeDeliveryRemaining': 42000,
  'total': total,
  'minimumOrder': 5000,
  'meetsMinimumOrder': true,
  'canCheckout': true,
  'promoCode': null,
};

FakeHttpClientAdapter _problem(
  int status,
  String code, {
  String title = 'عنوان',
  Map<String, Object?> extra = const {},
}) => FakeHttpClientAdapter.json(
  {
    'type': 'https://zebda.app/problems/$code',
    'title': title,
    'status': status,
    'code': code,
    ...extra,
  },
  status: status,
  contentType: 'application/problem+json',
);

void main() {
  late FakeHttpClientAdapter adapter;
  late ApiCheckoutRepository repository;

  void withAdapter(FakeHttpClientAdapter a) {
    adapter = a;
    final dio = createDio(
      _base,
      InMemoryTokenStore(accessToken: 'tok'),
      refresher: FakeSessionRefresher(),
    )..httpClientAdapter = adapter;
    repository = ApiCheckoutRepository(ZebdaApiClient(dio));
  }

  Future<CheckoutFailure> failureOf(PlaceOrderInput input) async {
    try {
      await repository.placeOrder(input, idempotencyKey: _key);
    } on CheckoutFailure catch (failure) {
      return failure;
    }
    fail('expected a CheckoutFailure');
  }

  Map<String, Object?> bodyOf(RequestOptions request) {
    final data = request.data;
    return (data is String ? jsonDecode(data) : data) as Map<String, Object?>;
  }

  group('201', () {
    test('POST /api/v1/orders with the body and the Idempotency-Key; maps '
        'the answer', () async {
      withAdapter(
        FakeHttpClientAdapter.json({
          'orderId': 'o-1',
          'orderNumber': 'ZB-260042',
          'status': 'Pending',
          'total': 7684,
        }, status: 201),
      );

      final placed = await repository.placeOrder(_input, idempotencyKey: _key);

      final request = adapter.requests.single;
      expect(request.method, 'POST');
      expect(request.uri.path, '/api/v1/orders');
      expect(request.headers['Idempotency-Key'], _key);
      expect(request.headers['Authorization'], 'Bearer tok');
      expect(bodyOf(request), {
        'addressId': 'a-1',
        'promoCode': 'ZEBDA10',
        'useCredit': true,
        'notes': 'الدور التالت',
        'expectedTotal': 7684,
      });
      expect(placed.orderId, 'o-1');
      expect(placed.orderNumber, 'ZB-260042');
      expect(placed.total, 7684);
    });

    test('no code and no notes: those members are left out', () async {
      withAdapter(
        FakeHttpClientAdapter.json({
          'orderId': 'o-1',
          'orderNumber': 'ZB-260042',
          'status': 'Pending',
          'total': 500,
        }, status: 201),
      );

      await repository.placeOrder(
        const PlaceOrderInput(addressId: 'a-1', expectedTotal: 500),
        idempotencyKey: _key,
      );

      expect(bodyOf(adapter.requests.single), {
        'addressId': 'a-1',
        'useCredit': true,
        'expectedTotal': 500,
      });
    });
  });

  group('checkout.price_changed', () {
    test('with a quote -> CheckoutPriceChanged with the new quote', () async {
      withAdapter(
        _problem(
          409,
          'checkout.price_changed',
          extra: {'quote': _quoteJson(total: 8000)},
        ),
      );

      final failure = await failureOf(_input);

      expect(failure, isA<CheckoutPriceChanged>());
      final quote = (failure as CheckoutPriceChanged).quote;
      expect(quote.total, 8000);
      expect(quote.lines.single.variantId, 'v-1');
      expect(quote.canCheckout, isTrue);
    });

    for (final (name, extra) in [
      ('missing', <String, Object?>{}),
      ('null', <String, Object?>{'quote': null}),
      ('not an object', <String, Object?>{'quote': 'x'}),
      ('a list', <String, Object?>{'quote': <Object>[]}),
      (
        'missing members',
        <String, Object?>{
          'quote': {'total': 8000},
        },
      ),
      (
        'a wrong type',
        <String, Object?>{
          'quote': {..._quoteJson(), 'total': 'many'},
        },
      ),
    ]) {
      test('quote $name -> a cart problem without a quote', () async {
        withAdapter(
          _problem(
            409,
            'checkout.price_changed',
            title: 'تغيّر إجمالي الطلب، راجع الإجمالي الجديد',
            extra: extra,
          ),
        );

        final failure = await failureOf(_input);

        expect(failure, isA<CheckoutCartProblem>());
        failure as CheckoutCartProblem;
        expect(failure.code, 'checkout.price_changed');
        expect(failure.title, 'تغيّر إجمالي الطلب، راجع الإجمالي الجديد');
        expect(failure.quote, isNull);
      });
    }
  });

  group('cart problems (Q codes)', () {
    for (final (status, code) in [
      (409, 'checkout.cart_has_issues'),
      (409, 'checkout.insufficient_stock'),
      (409, 'checkout.below_minimum_order'),
      (422, 'pricing.promo_invalid'),
      (422, 'pricing.promo_not_applicable'),
      (422, 'pricing.promo_limit_reached'),
      (422, 'pricing.promo_not_combinable'),
    ]) {
      test(
        '$status $code -> CheckoutCartProblem with title and quote',
        () async {
          withAdapter(
            _problem(
              status,
              code,
              title: 'راجع السلة',
              extra: {'quote': _quoteJson(total: 6000)},
            ),
          );

          final failure = await failureOf(_input);

          expect(failure, isA<CheckoutCartProblem>());
          failure as CheckoutCartProblem;
          expect(failure.code, code);
          expect(failure.title, 'راجع السلة');
          expect(failure.quote?.total, 6000);
        },
      );
    }

    test('a malformed quote on a Q code -> quote null', () async {
      withAdapter(
        _problem(409, 'checkout.cart_has_issues', extra: {'quote': 42}),
      );

      final failure = await failureOf(_input);

      expect((failure as CheckoutCartProblem).quote, isNull);
    });
  });

  for (final code in [
    'checkout.cart_empty',
    'common.idempotency_in_progress',
  ]) {
    test('409 $code -> CheckoutAlreadyPlaced (D7)', () async {
      withAdapter(_problem(409, code, title: 'سلتك فاضية، أضف منتجات الأول'));

      final failure = await failureOf(_input);

      expect(failure, isA<CheckoutAlreadyPlaced>());
      failure as CheckoutAlreadyPlaced;
      expect(failure.code, code);
      expect(failure.title, 'سلتك فاضية، أضف منتجات الأول');
    });
  }

  test('400 with errors.addressId -> CheckoutAddressInvalid', () async {
    withAdapter(
      _problem(
        400,
        'common.validation_failed',
        extra: {
          'errors': {
            'addressId': ['العنوان غير موجود'],
          },
        },
      ),
    );

    final failure = await failureOf(_input);

    expect(failure, isA<CheckoutAddressInvalid>());
    expect((failure as CheckoutAddressInvalid).message, 'العنوان غير موجود');
  });

  group('other failures', () {
    Future<CheckoutOtherFailure> otherOf(FakeHttpClientAdapter a) async {
      withAdapter(a);
      final failure = await failureOf(_input);
      expect(failure, isA<CheckoutOtherFailure>());
      return failure as CheckoutOtherFailure;
    }

    test('400 without errors.addressId -> other, not retryable', () async {
      final failure = await otherOf(
        _problem(
          400,
          'common.validation_failed',
          extra: {
            'errors': {
              'notes': ['طويل'],
            },
          },
        ),
      );
      expect(failure.isRetryable, isFalse);
    });

    test('429 -> other with the title, not retryable', () async {
      final failure = await otherOf(_problem(429, 'common.rate_limited'));
      expect((failure.failure as ApiProblem).status, 429);
      expect(failure.isRetryable, isFalse);
    });

    test('500 Problem -> retryable', () async {
      final failure = await otherOf(_problem(500, 'common.internal_error'));
      expect(failure.isRetryable, isTrue);
    });

    test('502 without a Problem body -> retryable', () async {
      final failure = await otherOf(
        FakeHttpClientAdapter(
          (_) => textResponse(
            'bad gateway',
            status: 502,
            contentType: 'text/plain',
          ),
        ),
      );
      expect(failure.failure, isA<UnexpectedFailure>());
      expect(failure.isRetryable, isTrue);
    });

    test('a timeout -> NetworkFailure, retryable', () async {
      final failure = await otherOf(
        FakeHttpClientAdapter.throwing(
          (options) => DioException.receiveTimeout(
            timeout: const Duration(seconds: 30),
            requestOptions: options,
          ),
        ),
      );
      expect(failure.failure, isA<NetworkFailure>());
      expect(failure.isRetryable, isTrue);
    });

    test(
      'a 201 body that cannot be read -> unexpected, not retryable',
      () async {
        final failure = await otherOf(
          FakeHttpClientAdapter.json({'orderId': 'o-1'}, status: 201),
        );
        expect(failure.failure, isA<UnexpectedFailure>());
        expect(failure.isRetryable, isFalse);
      },
    );
  });
}
