import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart'
    show ZebdaApiClient;
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/features/cart/data/api_cart_repository.dart';
import 'package:zebda_app/features/cart/domain/cart.dart';

import '../../support/fakes.dart';

/// P3 AC 4: DTO -> domain mapping of the 06 §1.2 `Quote` example and the
/// requests of the five cart operations, over a fake HTTP adapter.
final _base = Uri.parse('http://localhost:5080');

const _saleLine = {
  'variantId': 'v-1',
  'productId': 'p-1',
  'productName': 'لبن كامل الدسم',
  'variantName': '١ لتر',
  'imageUrl': '/api/v1/images/i-1/thumb',
  'quantity': 2,
  'unitPrice': 3500,
  'unitSalePrice': 3200,
  'lineSubtotal': 6400,
  'availability': 'Available',
  'maxPerOrder': 6,
  'issue': null,
};

const _issueLine = {
  'variantId': 'v-2',
  'productId': 'p-2',
  'productName': 'جبنة بيضاء',
  'variantName': '٢٥٠ جم',
  'imageUrl': null,
  'quantity': 5,
  'unitPrice': 4500,
  'unitSalePrice': null,
  'lineSubtotal': 22500,
  'availability': 'InsufficientStock',
  'maxPerOrder': null,
  'issue': {
    'code': 'cart.item_out_of_stock',
    'message': 'الكمية المطلوبة غير متوفرة حالياً، قلّل الكمية',
  },
};

Map<String, Object?> _quote({
  List<Object> lines = const [_saleLine, _issueLine],
  Object? promoCode = const {
    'code': 'ZEBDA10',
    'status': 'Applied',
    'message': 'تم تطبيق كود الخصم',
  },
}) => {
  'lines': lines,
  'subtotal': 6400,
  'discounts': [
    {
      'source': 'Promotion',
      'sourceId': 'promo-1',
      'label': 'خصم ١٠٪ على الألبان',
      'amount': 640,
    },
    {
      'source': 'PromoCode',
      'sourceId': 'code-1',
      'label': 'كود الخصم ZEBDA10',
      'amount': 576,
    },
    {
      'source': 'GroupReward',
      'sourceId': null,
      'label': 'مكافأة المجموعة',
      'amount': 100,
    },
  ],
  'discountTotal': 1216,
  'creditApplied': 0,
  'creditAvailable': 3000,
  'deliveryFee': 2500,
  'freeDeliveryThreshold': 50000,
  'freeDeliveryRemaining': 44816,
  'total': 7684,
  'minimumOrder': 15000,
  'meetsMinimumOrder': false,
  'canCheckout': false,
  'promoCode': promoCode,
  // D-040: unknown properties are ignored.
  'futureField': {'x': 1},
};

void main() {
  late FakeHttpClientAdapter adapter;
  late ApiCartRepository repository;

  void withAdapter(FakeHttpClientAdapter a) {
    adapter = a;
    final dio = createDio(
      _base,
      InMemoryTokenStore(accessToken: 'tok'),
      refresher: FakeSessionRefresher(),
    )..httpClientAdapter = adapter;
    repository = ApiCartRepository(ZebdaApiClient(dio));
  }

  FakeHttpClientAdapter noContent() => FakeHttpClientAdapter(
    (_) => textResponse('', status: 204, contentType: 'text/plain'),
  );

  /// The JSON body of the single request (a string or a map, depending on
  /// the generated method).
  Map<String, Object?> sentBody() {
    final data = adapter.requests.single.data;
    return (data is String ? jsonDecode(data) : data) as Map<String, Object?>;
  }

  test('getCart: GET /api/v1/cart maps every field of the 06 §1.2 '
      'example', () async {
    withAdapter(FakeHttpClientAdapter.json(_quote()));

    final quote = await repository.getCart();

    final request = adapter.requests.single;
    expect(request.method, 'GET');
    expect(request.uri.path, '/api/v1/cart');
    expect(request.headers['Authorization'], 'Bearer tok');

    expect(quote.lines, hasLength(2));
    final sale = quote.lines.first;
    expect(sale.variantId, 'v-1');
    expect(sale.productId, 'p-1');
    expect(sale.productName, 'لبن كامل الدسم');
    expect(sale.variantName, '١ لتر');
    expect(sale.imageUrl, '/api/v1/images/i-1/thumb');
    expect(sale.quantity, 2);
    expect(sale.unitPrice, 3500);
    expect(sale.unitSalePrice, 3200);
    expect(sale.lineSubtotal, 6400);
    expect(sale.availability, LineAvailability.available);
    expect(sale.maxPerOrder, 6);
    expect(sale.issue, isNull);

    final issue = quote.lines.last;
    expect(issue.imageUrl, isNull);
    expect(issue.unitSalePrice, isNull);
    expect(issue.maxPerOrder, isNull);
    expect(issue.availability, LineAvailability.insufficientStock);
    expect(issue.issue?.code, 'cart.item_out_of_stock');
    expect(
      issue.issue?.message,
      'الكمية المطلوبة غير متوفرة حالياً، قلّل الكمية',
    );

    expect(quote.subtotal, 6400);
    expect(quote.discounts, hasLength(3));
    final promotion = quote.discounts.first;
    expect(promotion.source, DiscountSource.promotion);
    expect(promotion.sourceId, 'promo-1');
    expect(promotion.label, 'خصم ١٠٪ على الألبان');
    expect(promotion.amount, 640);
    expect(quote.discounts[1].source, DiscountSource.promoCode);
    expect(quote.discounts[2].source, DiscountSource.groupReward);
    expect(quote.discounts[2].sourceId, isNull);
    expect(quote.discountTotal, 1216);
    expect(quote.creditApplied, 0);
    expect(quote.deliveryFee, 2500);
    expect(quote.freeDeliveryThreshold, 50000);
    expect(quote.freeDeliveryRemaining, 44816);
    expect(quote.total, 7684);
    expect(quote.minimumOrder, 15000);
    expect(quote.meetsMinimumOrder, isFalse);
    expect(quote.canCheckout, isFalse);
    expect(quote.promoCode?.code, 'ZEBDA10');
    expect(quote.promoCode?.status, PromoCodeStatus.applied);
    expect(quote.promoCode?.message, 'تم تطبيق كود الخصم');
    expect(quote.isEmpty, isFalse);
    expect(quote.lineFor('v-2'), same(issue));
    expect(quote.lineFor('v-x'), isNull);
  });

  test('promoCode null and an empty cart', () async {
    withAdapter(
      FakeHttpClientAdapter.json(_quote(lines: const [], promoCode: null)),
    );

    final quote = await repository.getCart();

    expect(quote.promoCode, isNull);
    expect(quote.isEmpty, isTrue);
  });

  for (final (value, status) in [
    ('Applied', PromoCodeStatus.applied),
    ('Invalid', PromoCodeStatus.invalid),
    ('NotApplicable', PromoCodeStatus.notApplicable),
    ('LimitReached', PromoCodeStatus.limitReached),
    ('NotCombinable', PromoCodeStatus.notCombinable),
  ]) {
    test('promoCode.status $value -> $status', () async {
      withAdapter(
        FakeHttpClientAdapter.json(
          _quote(promoCode: {'code': 'X', 'status': value, 'message': 'm'}),
        ),
      );

      expect((await repository.getCart()).promoCode?.status, status);
    });
  }

  for (final (value, availability) in [
    ('Available', LineAvailability.available),
    ('LowStock', LineAvailability.lowStock),
    ('InsufficientStock', LineAvailability.insufficientStock),
    ('OutOfStock', LineAvailability.outOfStock),
    ('Unavailable', LineAvailability.unavailable),
  ]) {
    test('availability $value -> $availability', () async {
      withAdapter(
        FakeHttpClientAdapter.json(
          _quote(
            lines: [
              {..._saleLine, 'availability': value},
            ],
          ),
        ),
      );

      expect(
        (await repository.getCart()).lines.single.availability,
        availability,
      );
    });
  }

  test('quote: POST /api/v1/cart/quote with { promoCode, useCredit: true '
      '}', () async {
    withAdapter(FakeHttpClientAdapter.json(_quote()));

    final quote = await repository.quote(promoCode: 'zebda10');

    final request = adapter.requests.single;
    expect(request.method, 'POST');
    expect(request.uri.path, '/api/v1/cart/quote');
    expect(sentBody(), {'promoCode': 'zebda10', 'useCredit': true});
    expect(quote.total, 7684);
  });

  test('quote without a code sends only useCredit: true', () async {
    withAdapter(FakeHttpClientAdapter.json(_quote(promoCode: null)));

    await repository.quote();

    expect(sentBody(), {'useCredit': true});
  });

  test(
    'setQuantity: PUT /api/v1/cart/items/{variantId} { quantity }',
    () async {
      withAdapter(noContent());

      await repository.setQuantity('v-1', 3);

      final request = adapter.requests.single;
      expect(request.method, 'PUT');
      expect(request.uri.path, '/api/v1/cart/items/v-1');
      expect(sentBody(), {'quantity': 3});
    },
  );

  test('remove: DELETE /api/v1/cart/items/{variantId}', () async {
    withAdapter(noContent());

    await repository.remove('v-2');

    final request = adapter.requests.single;
    expect(request.method, 'DELETE');
    expect(request.uri.path, '/api/v1/cart/items/v-2');
  });

  test('clear: DELETE /api/v1/cart', () async {
    withAdapter(noContent());

    await repository.clear();

    final request = adapter.requests.single;
    expect(request.method, 'DELETE');
    expect(request.uri.path, '/api/v1/cart');
  });

  test('409 cart.item_out_of_stock -> ApiProblem with its Arabic '
      'title', () async {
    withAdapter(
      FakeHttpClientAdapter(
        (_) => textResponse(
          '{"type":"https://zebda.app/errors/cart.item_out_of_stock",'
          '"title":"الكمية المطلوبة غير متوفرة حالياً","status":409,'
          '"code":"cart.item_out_of_stock"}',
          status: 409,
          contentType: 'application/problem+json',
        ),
      ),
    );

    await expectLater(
      repository.setQuantity('v-1', 9),
      throwsA(
        isA<ApiProblem>()
            .having((p) => p.status, 'status', 409)
            .having((p) => p.code, 'code', 'cart.item_out_of_stock')
            .having(
              (p) => p.title,
              'title',
              'الكمية المطلوبة غير متوفرة حالياً',
            ),
      ),
    );
  });

  test('connection error -> NetworkFailure', () async {
    withAdapter(
      FakeHttpClientAdapter.throwing(
        (o) =>
            DioException.connectionError(requestOptions: o, reason: 'offline'),
      ),
    );

    await expectLater(repository.getCart(), throwsA(isA<NetworkFailure>()));
  });

  test(
    'an unknown enum value (breaking, D-040) -> UnexpectedFailure',
    () async {
      withAdapter(
        FakeHttpClientAdapter.json(
          _quote(
            lines: [
              {..._saleLine, 'availability': 'Reserved'},
            ],
          ),
        ),
      );

      await expectLater(
        repository.quote(promoCode: 'X'),
        throwsA(isA<UnexpectedFailure>()),
      );
    },
  );
}
