import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart'
    show ZebdaApiClient;
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/features/notifications/data/api_notifications_repository.dart';
import 'package:zebda_app/features/notifications/domain/notifications.dart';

import '../../support/fakes.dart';

/// P4 C4: `GET /me/notifications` mapping (D-040: an unknown `type` fails
/// the whole call) and the two `POST /me/notifications/read` bodies.
final _base = Uri.parse('http://localhost:5080');

Map<String, Object?> _item({
  String id = 'n-1',
  String type = 'OrderStatus',
  bool isRead = false,
}) => {
  'id': id,
  'type': type,
  'title': 'تحديث طلبك ZB-260042',
  'body': 'طلبك في الطريق',
  'deepLink': '/orders/3f2b8c1e-6a4d-4e2f-9b7a-1c5d8e9f0a12',
  'isRead': isRead,
  'createdAt': '2026-12-22T11:55:00Z',
};

void main() {
  late FakeHttpClientAdapter adapter;
  late ApiNotificationsRepository repository;

  void withAdapter(FakeHttpClientAdapter a) {
    adapter = a;
    final dio = createDio(
      _base,
      InMemoryTokenStore(accessToken: 'tok'),
      refresher: FakeSessionRefresher(),
    )..httpClientAdapter = adapter;
    repository = ApiNotificationsRepository(ZebdaApiClient(dio));
  }

  Object? bodyOf(RequestOptions request) {
    final data = request.data;
    return data is String ? jsonDecode(data) : data;
  }

  test('list: GET /api/v1/me/notifications, mapped to the domain', () async {
    withAdapter(
      FakeHttpClientAdapter.json({
        'items': [_item(), _item(id: 'n-2', isRead: true)],
        'unreadCount': 1,
      }),
    );

    final inbox = await repository.list();

    final request = adapter.requests.single;
    expect(request.method, 'GET');
    expect(request.uri.path, '/api/v1/me/notifications');
    expect(request.headers['Authorization'], 'Bearer tok');
    expect(inbox.unreadCount, 1);
    expect(inbox.items, hasLength(2));
    final first = inbox.items.first;
    expect(first.id, 'n-1');
    expect(first.type, NotificationType.orderStatus);
    expect(first.title, 'تحديث طلبك ZB-260042');
    expect(first.body, 'طلبك في الطريق');
    expect(first.deepLink, '/orders/3f2b8c1e-6a4d-4e2f-9b7a-1c5d8e9f0a12');
    expect(first.isRead, isFalse);
    expect(first.createdAt, DateTime.utc(2026, 12, 22, 11, 55));
    expect(first.createdAt.isUtc, isTrue);
    expect(inbox.items.last.isRead, isTrue);
  });

  test('list: an empty inbox', () async {
    withAdapter(
      FakeHttpClientAdapter.json({'items': <Object>[], 'unreadCount': 0}),
    );

    final inbox = await repository.list();

    expect(inbox.items, isEmpty);
    expect(inbox.unreadCount, 0);
  });

  test(
    'list: an unknown type fails the call as UnexpectedFailure (D-040)',
    () async {
      withAdapter(
        FakeHttpClientAdapter.json({
          'items': [_item(type: 'Promo')],
          'unreadCount': 1,
        }),
      );

      await expectLater(repository.list(), throwsA(isA<UnexpectedFailure>()));
    },
  );

  test('list: a problem becomes ApiProblem', () async {
    withAdapter(
      FakeHttpClientAdapter.json(
        {
          'type': 'https://zebda.app/problems/profile.incomplete',
          'title': 'كمّل بياناتك الأول',
          'status': 403,
          'code': 'profile.incomplete',
        },
        status: 403,
        contentType: 'application/problem+json',
      ),
    );

    await expectLater(
      repository.list(),
      throwsA(
        isA<ApiProblem>().having((p) => p.code, 'code', 'profile.incomplete'),
      ),
    );
  });

  test('markRead: POST /me/notifications/read with {ids}', () async {
    withAdapter(
      FakeHttpClientAdapter(
        (_) => textResponse('', status: 204, contentType: 'text/plain'),
      ),
    );

    await repository.markRead(['n-1']);

    final request = adapter.requests.single;
    expect(request.method, 'POST');
    expect(request.uri.path, '/api/v1/me/notifications/read');
    expect(bodyOf(request), {
      'ids': ['n-1'],
    });
  });

  test('markAllRead: POST /me/notifications/read with {all: true}', () async {
    withAdapter(
      FakeHttpClientAdapter(
        (_) => textResponse('', status: 204, contentType: 'text/plain'),
      ),
    );

    await repository.markAllRead();

    final request = adapter.requests.single;
    expect(request.method, 'POST');
    expect(request.uri.path, '/api/v1/me/notifications/read');
    expect(bodyOf(request), {'all': true});
  });

  test('markRead: offline becomes NetworkFailure', () async {
    withAdapter(
      FakeHttpClientAdapter.throwing(
        (o) =>
            DioException.connectionError(requestOptions: o, reason: 'offline'),
      ),
    );

    await expectLater(
      repository.markRead(['n-1']),
      throwsA(isA<NetworkFailure>()),
    );
  });
}
