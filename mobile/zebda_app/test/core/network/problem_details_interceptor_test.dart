import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/correlation_id_interceptor.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/core/network/helpers.dart';

import '../../support/fakes.dart';

const _problemJson = 'application/problem+json; charset=utf-8';

Dio _dio(FakeHttpClientAdapter adapter) => createDio(
  Uri.parse('http://localhost:5080'),
  InMemoryTokenStore(),
  refresher: FakeSessionRefresher(),
)..httpClientAdapter = adapter;

Future<ApiFailure> _failureOf(Dio dio) async {
  try {
    await guardApi(() => dio.get<dynamic>('/api/v1/anything'));
  } on ApiFailure catch (failure) {
    return failure;
  }
  fail('Expected an ApiFailure');
}

void main() {
  test(
    '409 Problem Details -> ApiProblem with request correlation ID',
    () async {
      final adapter = FakeHttpClientAdapter.json(
        {
          'type': 'https://zebda.example/errors/cart.item_out_of_stock',
          'title': 'المنتج غير متوفر بالكمية المطلوبة',
          'status': 409,
          'code': 'cart.item_out_of_stock',
          'traceId': '00-x',
        },
        status: 409,
        contentType: _problemJson,
      );

      final failure = await _failureOf(_dio(adapter));

      final sentId = adapter.requests.single.headers[correlationIdHeader];
      expect(
        failure,
        isA<ApiProblem>()
            .having((p) => p.status, 'status', 409)
            .having((p) => p.code, 'code', 'cart.item_out_of_stock')
            .having(
              (p) => p.title,
              'title',
              'المنتج غير متوفر بالكمية المطلوبة',
            )
            .having((p) => p.traceId, 'traceId', '00-x')
            .having((p) => p.errors, 'errors', isEmpty)
            .having((p) => p.correlationId, 'correlationId', sentId),
      );
      expect(sentId, isNotNull);
    },
  );

  test('correlation ID echoed by the server takes precedence', () async {
    final adapter = FakeHttpClientAdapter.json(
      {'title': 'غير موجود', 'status': 404, 'code': 'common.not_found'},
      status: 404,
      contentType: _problemJson,
      headers: {
        correlationIdHeader: ['server-echo'],
      },
    );

    final failure = await _failureOf(_dio(adapter));

    expect(failure.correlationId, 'server-echo');
  });

  test('400 validation errors are parsed', () async {
    final adapter = FakeHttpClientAdapter.json(
      {
        'title': 'البيانات المُرسلة غير صحيحة',
        'status': 400,
        'code': 'common.validation_failed',
        'errors': {
          'phone': ['رقم الهاتف غير صحيح', 'مطلوب'],
        },
      },
      status: 400,
      contentType: _problemJson,
    );

    final failure = await _failureOf(_dio(adapter));

    expect(failure, isA<ApiProblem>());
    expect((failure as ApiProblem).errors['phone'], [
      'رقم الهاتف غير صحيح',
      'مطلوب',
    ]);
  });

  for (final malformed in <Object?>[
    'oops',
    42,
    ['phone'],
    {'phone': 'not-a-list'},
  ]) {
    test(
      'malformed errors ($malformed) -> ApiProblem with empty errors',
      () async {
        final adapter = FakeHttpClientAdapter.json(
          {
            'title': 'البيانات المُرسلة غير صحيحة',
            'status': 400,
            'code': 'common.validation_failed',
            'errors': malformed,
          },
          status: 400,
          contentType: _problemJson,
        );

        final failure = await _failureOf(_dio(adapter));

        expect(
          failure,
          isA<ApiProblem>()
              .having((p) => p.code, 'code', 'common.validation_failed')
              .having((p) => p.errors, 'errors', isEmpty),
        );
      },
    );
  }

  test('non-string entries inside an errors list are skipped', () async {
    final adapter = FakeHttpClientAdapter.json(
      {
        'title': 't',
        'code': 'common.validation_failed',
        'errors': {
          'phone': ['ok', 1, null],
        },
      },
      status: 400,
      contentType: _problemJson,
    );

    final failure = await _failureOf(_dio(adapter)) as ApiProblem;

    expect(failure.errors, {
      'phone': ['ok'],
    });
    expect(failure.status, 400, reason: 'falls back to the HTTP status');
  });

  test('Problem shape is detected without the problem content type', () async {
    final adapter = FakeHttpClientAdapter.json({
      'title': 'ممنوع',
      'status': 403,
      'code': 'common.forbidden',
    }, status: 403);

    final failure = await _failureOf(_dio(adapter));

    expect(
      failure,
      isA<ApiProblem>().having((p) => p.code, 'code', 'common.forbidden'),
    );
  });

  test('500 with a non-JSON body -> UnexpectedFailure(500)', () async {
    final adapter = FakeHttpClientAdapter(
      (_) => textResponse(
        '<html>boom</html>',
        status: 500,
        contentType: 'text/html',
      ),
    );

    final failure = await _failureOf(_dio(adapter));

    expect(
      failure,
      isA<UnexpectedFailure>().having((f) => f.status, 'status', 500),
    );
    expect(failure.correlationId, isNotNull);
  });

  test('500 with a non-Problem JSON body -> UnexpectedFailure(500)', () async {
    final adapter = FakeHttpClientAdapter.json({
      'message': 'boom',
    }, status: 500);

    final failure = await _failureOf(_dio(adapter));

    expect(
      failure,
      isA<UnexpectedFailure>().having((f) => f.status, 'status', 500),
    );
  });

  test(
    '500 with invalid JSON under a JSON content type -> UnexpectedFailure',
    () async {
      final adapter = FakeHttpClientAdapter(
        (_) =>
            textResponse('{not json', status: 500, contentType: _problemJson),
      );

      final failure = await _failureOf(_dio(adapter));

      expect(failure, isA<UnexpectedFailure>());
    },
  );

  test('problem+json without code/title -> UnexpectedFailure', () async {
    final adapter = FakeHttpClientAdapter(
      (_) => textResponse(
        jsonEncode({'status': 502}),
        status: 502,
        contentType: _problemJson,
      ),
    );

    final failure = await _failureOf(_dio(adapter));

    expect(
      failure,
      isA<UnexpectedFailure>().having((f) => f.status, 'status', 502),
    );
  });

  final networkErrors = <String, DioException Function(RequestOptions)>{
    'connection error': (o) =>
        DioException.connectionError(requestOptions: o, reason: 'refused'),
    'connect timeout': (o) => DioException.connectionTimeout(
      requestOptions: o,
      timeout: const Duration(seconds: 10),
    ),
    'receive timeout': (o) => DioException.receiveTimeout(
      requestOptions: o,
      timeout: const Duration(seconds: 15),
    ),
    'send timeout': (o) => DioException.sendTimeout(
      requestOptions: o,
      timeout: const Duration(seconds: 15),
    ),
  };
  networkErrors.forEach((name, error) {
    test('$name -> NetworkFailure', () async {
      final adapter = FakeHttpClientAdapter.throwing(error);

      final failure = await _failureOf(_dio(adapter));

      expect(failure, isA<NetworkFailure>());
      expect(
        failure.correlationId,
        adapter.requests.single.headers[correlationIdHeader],
      );
    });
  });

  test('cancellation -> UnexpectedFailure', () async {
    final adapter = FakeHttpClientAdapter.throwing(
      (o) => DioException.requestCancelled(requestOptions: o, reason: 'x'),
    );

    final failure = await _failureOf(_dio(adapter));

    expect(failure, isA<UnexpectedFailure>());
  });

  test('guardApi maps a non-Dio error to UnexpectedFailure', () async {
    await expectLater(
      guardApi<void>(() => Future.error(const FormatException('bad'))),
      throwsA(isA<UnexpectedFailure>()),
    );
  });
}
