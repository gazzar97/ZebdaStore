import 'dart:async';
import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/auth_interceptor.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/core/network/helpers.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/features/auth/data/api_auth_repository.dart';
import 'package:zebda_app/features/auth/data/token_refresher.dart';

import '../../support/fakes.dart';

const _refreshPath = '/api/v1/auth/token/refresh';
final _base = Uri.parse('http://localhost:5080');

ResponseBody _json(Object body, {int status = 200}) => textResponse(
  jsonEncode(body),
  status: status,
  contentType: status >= 400
      ? 'application/problem+json'
      : 'application/json; charset=utf-8',
);

ResponseBody _problem(int status, String code) =>
    _json({'title': 'عنوان', 'status': status, 'code': code}, status: status);

Map<String, Object?> _tokenPair(String access, String refresh) => {
  'accessToken': access,
  'accessTokenExpiresAt': '2026-12-10T14:18:00Z',
  'refreshToken': refresh,
  'refreshTokenExpiresAt': '2027-01-09T14:03:00Z',
  'customer': {
    'id': 'c-1',
    'fullName': 'أحمد',
    'profileComplete': true,
    'isNew': false,
    'passwordSet': true,
  },
};

String? _auth(RequestOptions o) => o.headers['Authorization'] as String?;

Object? _bodyOf(RequestOptions o) {
  final data = o.data;
  return data is String ? jsonDecode(data) : data;
}

/// App Dio + real [TokenRefresher] over a separate auth Dio, both on one
/// fake adapter.
class _Harness {
  _Harness({required this.store, required FakeHandler handler})
    : adapter = FakeHttpClientAdapter(handler) {
    final authDio = createAuthDio(_base)..httpClientAdapter = adapter;
    refresher = TokenRefresher(
      authRepository: ApiAuthRepository(ZebdaApiClient(authDio)),
      tokenStore: store,
      deviceIdStore: FakeDeviceIdStore('dev-1'),
    );
    dio = createDio(_base, store, refresher: counting)
      ..httpClientAdapter = adapter;
  }

  /// Counts how often the interceptor asks for a refresh (single-flight
  /// means many asks, one HTTP rotation).
  late final counting = _CountingRefresher(() => refresher);

  final InMemoryTokenStore store;
  final FakeHttpClientAdapter adapter;
  late final TokenRefresher refresher;
  late final Dio dio;

  List<RequestOptions> get refreshCalls =>
      adapter.requests.where((r) => r.path == _refreshPath).toList();
  List<RequestOptions> get apiCalls =>
      adapter.requests.where((r) => r.path != _refreshPath).toList();
}

/// Server where only `Bearer new` is valid and refresh answers [refresh].
FakeHandler _server(ResponseBody Function() refresh) => (options) {
  if (options.path == _refreshPath) {
    return refresh();
  }
  return _auth(options) == 'Bearer new'
      ? _json({'path': options.path})
      : _problem(401, 'common.unauthorized');
};

class _ThrowingTokenStore extends InMemoryTokenStore {
  @override
  Future<String?> readAccessToken() => Future.error(StateError('keystore'));
}

void main() {
  group('token attachment', () {
    late FakeHttpClientAdapter adapter;

    Dio dioWith(InMemoryTokenStore store) =>
        createDio(_base, store, refresher: FakeSessionRefresher())
          ..httpClientAdapter = adapter;

    setUp(() => adapter = FakeHttpClientAdapter.json({'ok': true}));

    test('adds a Bearer token when one is stored', () async {
      await dioWith(InMemoryTokenStore(accessToken: 'abc')).get<dynamic>('/x');

      expect(_auth(adapter.requests.single), 'Bearer abc');
    });

    test('sends no Authorization header without a token', () async {
      await dioWith(InMemoryTokenStore()).get<dynamic>('/x');

      expect(
        adapter.requests.single.headers.containsKey('Authorization'),
        isFalse,
      );
    });

    test('storage-read failure sends the request without a token', () async {
      await dioWith(_ThrowingTokenStore()).get<dynamic>('/x');

      expect(adapter.requests, hasLength(1));
      expect(
        adapter.requests.single.headers.containsKey('Authorization'),
        isFalse,
      );
    });

    test('anonymous requests never carry Authorization', () async {
      await dioWith(InMemoryTokenStore(accessToken: 'abc')).get<dynamic>(
        '/x',
        options: Options(
          extra: {anonymousExtraKey: true},
          headers: {'authorization': 'Bearer stale'},
        ),
      );

      expect(
        adapter.requests.single.headers.keys.map((k) => k.toLowerCase()),
        isNot(contains('authorization')),
      );
    });
  });

  group('401 refresh and retry (AC 7)', () {
    test('two concurrent 401s cause exactly one refresh and both are retried '
        'once with the new token', () async {
      // The refresh response is held until BOTH requests got their 401 and
      // both asked for a refresh, so the two really overlap.
      final bothAsked = Completer<void>();
      var unauthorized = 0;
      late final _Harness h;
      h = _Harness(
        store: InMemoryTokenStore(accessToken: 'old', refreshToken: 'r-old'),
        handler: (options) async {
          if (options.path == _refreshPath) {
            await bothAsked.future;
            return _json(_tokenPair('new', 'r-new'));
          }
          if (_auth(options) == 'Bearer new') {
            return _json({'path': options.path});
          }
          unauthorized++;
          return _problem(401, 'common.unauthorized');
        },
      );
      h.counting.onCall = () {
        if (h.counting.calls == 2 && !bothAsked.isCompleted) {
          bothAsked.complete();
        }
      };

      final results = await Future.wait([
        h.dio.get<dynamic>('/a'),
        h.dio.get<dynamic>('/b'),
      ]);

      expect(unauthorized, 2);
      expect(h.counting.calls, 2, reason: 'both 401s asked for a refresh');
      expect(results.map((r) => r.statusCode), [200, 200]);
      expect(h.refreshCalls, hasLength(1), reason: 'single-flight');
      final body = _bodyOf(h.refreshCalls.single);
      expect(body, {'refreshToken': 'r-old', 'deviceId': 'dev-1'});
      expect(
        h.refreshCalls.single.headers.containsKey('Authorization'),
        isFalse,
      );
      expect(h.apiCalls.map(_auth), [
        'Bearer old',
        'Bearer old',
        'Bearer new',
        'Bearer new',
      ]);
      expect(
        h.apiCalls.where((r) => r.extra[authRetriedExtraKey] == true),
        hasLength(2),
      );
      expect(h.store.accessToken, 'new');
      expect(h.store.refreshToken, 'r-new');
    });

    test('a 401 on the retried request is not refreshed again', () async {
      final h = _Harness(
        store: InMemoryTokenStore(accessToken: 'old', refreshToken: 'r-old'),
        // Refresh works but the API still refuses the new token.
        handler: (options) => options.path == _refreshPath
            ? _json(_tokenPair('newer', 'r-new'))
            : _problem(401, 'common.unauthorized'),
      );

      await expectLater(
        guardApi(() => h.dio.get<dynamic>('/a')),
        throwsA(isA<ApiProblem>().having((p) => p.status, 'status', 401)),
      );
      expect(h.refreshCalls, hasLength(1));
      expect(h.apiCalls, hasLength(2));
    });

    test('refresh 401 auth.refresh_invalid clears tokens and ends the '
        'session; the original error surfaces', () async {
      final h = _Harness(
        store: InMemoryTokenStore(accessToken: 'old', refreshToken: 'r-old'),
        handler: _server(() => _problem(401, 'auth.refresh_invalid')),
      );
      var ended = 0;
      h.refresher.sessionEnded.listen((_) => ended++);

      await expectLater(
        guardApi(() => h.dio.get<dynamic>('/a')),
        throwsA(
          isA<ApiProblem>().having(
            (p) => p.code,
            'code',
            'common.unauthorized',
          ),
        ),
      );
      expect(h.store.accessToken, isNull);
      expect(h.store.refreshToken, isNull);
      expect(ended, 1);
      expect(h.apiCalls, hasLength(1), reason: 'no retry');
    });

    test(
      'refresh network failure: original error surfaces, tokens kept',
      () async {
        final h = _Harness(
          store: InMemoryTokenStore(accessToken: 'old', refreshToken: 'r-old'),
          handler: (options) {
            if (options.path == _refreshPath) {
              throw DioException.connectionError(
                requestOptions: options,
                reason: 'offline',
              );
            }
            return _problem(401, 'common.unauthorized');
          },
        );

        await expectLater(
          guardApi(() => h.dio.get<dynamic>('/a')),
          throwsA(isA<ApiProblem>().having((p) => p.status, 'status', 401)),
        );
        expect(h.store.accessToken, 'old');
        expect(h.store.refreshToken, 'r-old');
        expect(h.apiCalls, hasLength(1));
      },
    );

    test('anonymous 401 is never refreshed', () async {
      final h = _Harness(
        store: InMemoryTokenStore(accessToken: 'old', refreshToken: 'r-old'),
        handler: _server(() => _json(_tokenPair('new', 'r-new'))),
      );

      await expectLater(
        guardApi(
          () => h.dio.get<dynamic>(
            '/a',
            options: Options(extra: {anonymousExtraKey: true}),
          ),
        ),
        throwsA(isA<ApiProblem>()),
      );
      expect(h.refreshCalls, isEmpty);
      expect(h.apiCalls.single.headers.containsKey('Authorization'), isFalse);
    });

    test('a 401 to a request sent without a token is not refreshed', () async {
      final h = _Harness(
        store: InMemoryTokenStore(refreshToken: 'r-old'),
        handler: _server(() => _json(_tokenPair('new', 'r-new'))),
      );

      await expectLater(
        guardApi(() => h.dio.get<dynamic>('/a')),
        throwsA(isA<ApiProblem>()),
      );
      expect(h.refreshCalls, isEmpty);
    });

    test('non-401 errors pass through without refresh', () async {
      final h = _Harness(
        store: InMemoryTokenStore(accessToken: 'old', refreshToken: 'r-old'),
        handler: (options) => _problem(403, 'profile.incomplete'),
      );

      await expectLater(
        guardApi(() => h.dio.get<dynamic>('/a')),
        throwsA(
          isA<ApiProblem>().having((p) => p.code, 'code', 'profile.incomplete'),
        ),
      );
      expect(h.refreshCalls, isEmpty);
    });

    test(
      'a token rotated meanwhile is reused without another refresh',
      () async {
        final store = InMemoryTokenStore(accessToken: 'old', refreshToken: 'r');
        final refresher = FakeSessionRefresher(
          outcome: RefreshOutcome.refreshed,
        );
        final adapter = FakeHttpClientAdapter((options) {
          if (_auth(options) == 'Bearer old') {
            // Another caller rotated while this request was in flight.
            store.accessToken = 'new';
            return _problem(401, 'common.unauthorized');
          }
          return _json({'ok': true});
        });
        final dio = createDio(_base, store, refresher: refresher)
          ..httpClientAdapter = adapter;

        final response = await dio.get<dynamic>('/a');

        expect(response.statusCode, 200);
        expect(refresher.calls, 0);
        expect(adapter.requests.map(_auth), ['Bearer old', 'Bearer new']);
      },
    );
  });
}

class _CountingRefresher implements SessionRefresher {
  _CountingRefresher(this._inner);

  final SessionRefresher Function() _inner;
  int calls = 0;
  void Function()? onCall;

  @override
  Future<RefreshOutcome> refresh() {
    calls++;
    final result = _inner().refresh();
    onCall?.call();
    return result;
  }
}
