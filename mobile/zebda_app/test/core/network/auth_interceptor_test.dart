import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/auth_interceptor.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/core/network/helpers.dart';

import '../../support/fakes.dart';

void main() {
  late FakeHttpClientAdapter adapter;

  Dio dioWith(InMemoryTokenStore store) =>
      createDio(Uri.parse('http://localhost:5080'), store)
        ..httpClientAdapter = adapter;

  setUp(() {
    adapter = FakeHttpClientAdapter.json({'ok': true});
  });

  test('adds a Bearer token when one is stored', () async {
    final dio = dioWith(InMemoryTokenStore(accessToken: 'abc'));

    await dio.get<dynamic>('/x');

    expect(adapter.requests.single.headers['Authorization'], 'Bearer abc');
  });

  test('sends no Authorization header without a token', () async {
    final dio = dioWith(InMemoryTokenStore());

    await dio.get<dynamic>('/x');

    expect(
      adapter.requests.single.headers.containsKey('Authorization'),
      isFalse,
    );
  });

  test('anonymous requests opt out even with a stored token', () async {
    final dio = dioWith(InMemoryTokenStore(accessToken: 'abc'));

    await dio.get<dynamic>(
      '/x',
      options: Options(extra: {anonymousExtraKey: true}),
    );

    expect(
      adapter.requests.single.headers.containsKey('Authorization'),
      isFalse,
    );
  });

  test('401 is passed through unchanged, without any refresh call', () async {
    adapter = FakeHttpClientAdapter.json(
      {
        'title': 'يجب تسجيل الدخول أولاً',
        'status': 401,
        'code': 'common.unauthorized',
      },
      status: 401,
      contentType: 'application/problem+json',
    );
    final dio = dioWith(
      InMemoryTokenStore(accessToken: 'expired', refreshToken: 'r'),
    );

    await expectLater(
      guardApi(() => dio.get<dynamic>('/x')),
      throwsA(
        isA<ApiProblem>()
            .having((p) => p.status, 'status', 401)
            .having((p) => p.code, 'code', 'common.unauthorized'),
      ),
    );
    expect(adapter.requests, hasLength(1), reason: 'no refresh or retry');
  });

  test('onError forwards the same exception', () {
    final interceptor = AuthInterceptor(InMemoryTokenStore());
    final err = DioException.badResponse(
      statusCode: 401,
      requestOptions: RequestOptions(path: '/x'),
      response: Response<void>(
        requestOptions: RequestOptions(path: '/x'),
        statusCode: 401,
      ),
    );
    final handler = _RecordingErrorHandler();

    interceptor.onError(err, handler);

    expect(handler.forwarded, same(err));
  });
}

class _RecordingErrorHandler extends ErrorInterceptorHandler {
  DioException? forwarded;

  @override
  void next(DioException error) => forwarded = error;
}
