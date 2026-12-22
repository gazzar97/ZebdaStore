import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart'
    show ZebdaApiClient;
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/features/orders/data/api_orders_repository.dart';
import 'package:zebda_app/features/orders/domain/orders.dart';

import '../../support/fakes.dart';

/// P4 C2: DTO -> domain mapping of `GET /orders`, `GET /orders/{id}` and
/// the `POST /orders/{id}/cancel` request, over a fake HTTP adapter.
final _base = Uri.parse('http://localhost:5080');

Map<String, Object?> _summary({
  String id = 'o-1',
  String status = 'Pending',
  String? imageUrl = '/api/v1/images/i-1/thumb',
}) => {
  'id': id,
  'orderNumber': 'ZB-260001',
  'status': status,
  'placedAt': '2026-12-22T10:00:00Z',
  'total': 12550,
  'itemCount': 3,
  'imageUrl': imageUrl,
};

Map<String, Object?> _details({
  String status = 'Cancelled',
  Map<String, Object?>? address,
}) => {
  'id': 'o-1',
  'orderNumber': 'ZB-260001',
  'status': status,
  'placedAt': '2026-12-22T10:00:00Z',
  'items': [
    {
      'variantId': 'v-1',
      'productId': 'p-1',
      'productName': 'لبن',
      'variantName': '١ لتر',
      'imageUrl': null,
      'quantity': 2,
      'unitPrice': 3500,
      'unitSalePrice': 3200,
      'lineSubtotal': 6400,
    },
  ],
  'discounts': [
    for (final source in [
      'Promotion',
      'PromoCode',
      'GroupReward',
      'RewardCredit',
    ])
      {'source': source, 'label': 'خصم $source', 'amount': 100},
  ],
  'subtotal': 6400,
  'discountTotal': 400,
  'creditApplied': 0,
  'deliveryFee': 0,
  'total': 6000,
  'promoCode': null,
  'notes': null,
  'deliveryAddress':
      address ??
      {
        'label': 'البيت',
        'governorate': 'القاهرة',
        'cityArea': 'مدينة نصر',
        'street': null,
        'building': null,
        'floor': null,
        'apartment': null,
        'landmark': null,
      },
  'timeline': [
    {'status': 'Pending', 'at': '2026-12-22T10:00:00Z'},
    {'status': 'Confirmed', 'at': '2026-12-22T10:30:00Z'},
    {'status': 'Cancelled', 'at': '2026-12-22T11:00:00Z'},
  ],
  'canCancel': false,
  'cancellationReason': 'غيرت رأيي',
  // D-040: unknown properties are ignored.
  'groupId': null,
};

void main() {
  late FakeHttpClientAdapter adapter;
  late ApiOrdersRepository repository;

  void withAdapter(FakeHttpClientAdapter a) {
    adapter = a;
    final dio = createDio(
      _base,
      InMemoryTokenStore(accessToken: 'tok'),
      refresher: FakeSessionRefresher(),
    )..httpClientAdapter = adapter;
    repository = ApiOrdersRepository(ZebdaApiClient(dio));
  }

  group('list', () {
    test('GET /api/v1/orders?page&pageSize maps every field', () async {
      withAdapter(
        FakeHttpClientAdapter.json({
          'items': [
            _summary(),
            _summary(id: 'o-2', status: 'OutForDelivery', imageUrl: null),
          ],
          'page': 2,
          'pageSize': 20,
          'totalCount': 22,
        }),
      );

      final page = await repository.list(page: 2, pageSize: 20);

      final request = adapter.requests.single;
      expect(request.method, 'GET');
      expect(request.uri.path, '/api/v1/orders');
      expect(request.uri.queryParameters, {'page': '2', 'pageSize': '20'});
      expect(request.headers['Authorization'], 'Bearer tok');
      expect(page.page, 2);
      expect(page.pageSize, 20);
      expect(page.totalCount, 22);
      final first = page.items.first;
      expect(first.id, 'o-1');
      expect(first.orderNumber, 'ZB-260001');
      expect(first.status, OrderStatus.pending);
      expect(first.placedAt, DateTime.utc(2026, 12, 22, 10));
      expect(first.placedAt.isUtc, isTrue);
      expect(first.total, 12550);
      expect(first.itemCount, 3);
      expect(first.imageUrl, '/api/v1/images/i-1/thumb');
      expect(page.items.last.status, OrderStatus.outForDelivery);
      expect(page.items.last.imageUrl, isNull);
    });

    test('every wire status maps to its domain status', () async {
      const wire = {
        'Pending': OrderStatus.pending,
        'Confirmed': OrderStatus.confirmed,
        'Preparing': OrderStatus.preparing,
        'OutForDelivery': OrderStatus.outForDelivery,
        'Delivered': OrderStatus.delivered,
        'Cancelled': OrderStatus.cancelled,
        'Returned': OrderStatus.returned,
      };
      withAdapter(
        FakeHttpClientAdapter.json({
          'items': [for (final s in wire.keys) _summary(status: s)],
          'page': 1,
          'pageSize': 20,
          'totalCount': wire.length,
        }),
      );

      final page = await repository.list(page: 1, pageSize: 20);

      expect(page.items.map((o) => o.status), wire.values);
    });

    test(
      'a status filter is sent with its wire value; unknown sends none',
      () async {
        withAdapter(
          FakeHttpClientAdapter.json({
            'items': <Object>[],
            'page': 1,
            'pageSize': 20,
            'totalCount': 0,
          }),
        );

        await repository.list(
          page: 1,
          pageSize: 20,
          status: OrderStatus.outForDelivery,
        );
        await repository.list(
          page: 1,
          pageSize: 20,
          status: OrderStatus.unknown,
        );

        expect(
          adapter.requests.first.uri.queryParameters['status'],
          'OutForDelivery',
        );
        expect(
          adapter.requests.last.uri.queryParameters.containsKey('status'),
          isFalse,
        );
      },
    );

    test('an unknown status in a list body -> UnexpectedFailure, not a throw '
        'of anything else (C2-1, D-040)', () async {
      withAdapter(
        FakeHttpClientAdapter.json({
          'items': [_summary(), _summary(id: 'o-2', status: 'OnHold')],
          'page': 1,
          'pageSize': 20,
          'totalCount': 2,
        }),
      );

      await expectLater(
        repository.list(page: 1, pageSize: 20),
        throwsA(isA<UnexpectedFailure>()),
      );
    });
  });

  group('get', () {
    test('GET /api/v1/orders/{id} maps details incl. nullables', () async {
      withAdapter(FakeHttpClientAdapter.json(_details()));

      final order = await repository.get('o-1');

      final request = adapter.requests.single;
      expect(request.method, 'GET');
      expect(request.uri.path, '/api/v1/orders/o-1');
      expect(order.id, 'o-1');
      expect(order.status, OrderStatus.cancelled);
      expect(order.placedAt, DateTime.utc(2026, 12, 22, 10));
      final line = order.items.single;
      expect(line.variantId, 'v-1');
      expect(line.productId, 'p-1');
      expect(line.productName, 'لبن');
      expect(line.variantName, '١ لتر');
      expect(line.imageUrl, isNull);
      expect(line.quantity, 2);
      expect(line.unitPrice, 3500);
      expect(line.unitSalePrice, 3200);
      expect(line.lineSubtotal, 6400);
      expect(order.discounts.map((d) => d.source), [
        OrderDiscountSource.promotion,
        OrderDiscountSource.promoCode,
        OrderDiscountSource.groupReward,
        OrderDiscountSource.rewardCredit,
      ]);
      expect(order.discounts.first.label, 'خصم Promotion');
      expect(order.discounts.first.amount, 100);
      expect(order.subtotal, 6400);
      expect(order.discountTotal, 400);
      expect(order.creditApplied, 0);
      expect(order.deliveryFee, 0);
      expect(order.total, 6000);
      expect(order.promoCode, isNull);
      expect(order.notes, isNull);
      final address = order.deliveryAddress;
      expect(address.label, 'البيت');
      expect(address.governorate, 'القاهرة');
      expect(address.cityArea, 'مدينة نصر');
      expect(address.street, isNull);
      expect(address.building, isNull);
      expect(address.floor, isNull);
      expect(address.apartment, isNull);
      expect(address.landmark, isNull);
      expect(order.timeline.map((s) => s.status), [
        OrderStatus.pending,
        OrderStatus.confirmed,
        OrderStatus.cancelled,
      ]);
      expect(order.timeline.last.at, DateTime.utc(2026, 12, 22, 11));
      expect(order.canCancel, isFalse);
      expect(order.cancellationReason, 'غيرت رأيي');
    });

    test('a full address and set promo code / notes are kept', () async {
      final body = _details(
        status: 'Pending',
        address: {
          'label': 'الشغل',
          'governorate': 'الجيزة',
          'cityArea': 'الدقي',
          'street': 'شارع التحرير',
          'building': '5',
          'floor': '2',
          'apartment': '4',
          'landmark': 'قدام البنك',
        },
      )..addAll({'promoCode': 'ZEBDA10', 'notes': 'بسرعة', 'canCancel': true});
      withAdapter(FakeHttpClientAdapter.json(body));

      final order = await repository.get('o-1');

      expect(order.promoCode, 'ZEBDA10');
      expect(order.notes, 'بسرعة');
      expect(order.canCancel, isTrue);
      expect(order.deliveryAddress.street, 'شارع التحرير');
      expect(order.deliveryAddress.building, '5');
      expect(order.deliveryAddress.floor, '2');
      expect(order.deliveryAddress.apartment, '4');
      expect(order.deliveryAddress.landmark, 'قدام البنك');
    });

    test('an unknown status -> UnexpectedFailure', () async {
      withAdapter(FakeHttpClientAdapter.json(_details(status: 'Lost')));

      await expectLater(
        repository.get('o-1'),
        throwsA(isA<UnexpectedFailure>()),
      );
    });

    test('404 -> ApiProblem(404)', () async {
      withAdapter(
        FakeHttpClientAdapter.json(
          {'title': 'غير موجود', 'status': 404, 'code': 'common.not_found'},
          status: 404,
          contentType: 'application/problem+json',
        ),
      );

      await expectLater(
        repository.get('x'),
        throwsA(isA<ApiProblem>().having((p) => p.status, 'status', 404)),
      );
    });
  });

  group('cancel', () {
    test('POST /api/v1/orders/{id}/cancel with the reason', () async {
      withAdapter(
        FakeHttpClientAdapter(
          (_) => textResponse('', status: 204, contentType: 'text/plain'),
        ),
      );

      await repository.cancel('o-1', 'طلبت بالغلط');

      final request = adapter.requests.single;
      expect(request.method, 'POST');
      expect(request.uri.path, '/api/v1/orders/o-1/cancel');
      final data = request.data;
      expect(data is String ? jsonDecode(data) : data, {
        'reason': 'طلبت بالغلط',
      });
    });

    test('409 order.cannot_cancel -> ApiProblem with that code', () async {
      withAdapter(
        FakeHttpClientAdapter.json(
          {
            'title': 'لا يمكن إلغاء الطلب الآن',
            'status': 409,
            'code': 'order.cannot_cancel',
          },
          status: 409,
          contentType: 'application/problem+json',
        ),
      );

      await expectLater(
        repository.cancel('o-1', 'x'),
        throwsA(
          isA<ApiProblem>().having(
            (p) => p.code,
            'code',
            'order.cannot_cancel',
          ),
        ),
      );
    });
  });
}
