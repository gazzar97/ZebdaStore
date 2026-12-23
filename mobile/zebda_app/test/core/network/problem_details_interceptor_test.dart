import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/auth_interceptor.dart';
import 'package:zebda_app/core/network/correlation_id_interceptor.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/core/network/helpers.dart';
import 'package:zebda_app/core/network/session_refresher.dart';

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

  group('extensions (C1-1)', () {
    test('every non-standard top-level member is kept as raw JSON; the '
        'quote parses with the generated Quote', () async {
      final adapter = FakeHttpClientAdapter.json(
        {
          'type': 'https://zebda.example/errors/checkout.price_changed',
          'title': 'تغيّر إجمالي الطلب',
          'status': 409,
          'detail': 'd',
          'instance': '/api/v1/orders',
          'code': 'checkout.price_changed',
          'traceId': '00-x',
          'errors': {
            'x': ['y'],
          },
          'quote': _quoteJson,
          'foo': 1,
        },
        status: 409,
        contentType: _problemJson,
      );

      final failure = await _failureOf(_dio(adapter)) as ApiProblem;

      expect(failure.extensions.keys, unorderedEquals(['quote', 'foo']));
      expect(failure.extensions['foo'], 1);
      expect(failure.extensions['quote'], isA<Map<String, dynamic>>());
      final quote = Quote.fromJson(
        failure.extensions['quote']! as Map<String, Object?>,
      );
      expect(quote.total, 7684);
      expect(quote.canCheckout, isTrue);
      expect(quote.lines.single.variantId, 'v-1');
      expect(
        () => failure.extensions['bar'] = 2,
        throwsUnsupportedError,
        reason: 'read-only',
      );
    });

    test('a problem without extension members has none', () async {
      final adapter = FakeHttpClientAdapter.json(
        {'title': 't', 'status': 404, 'code': 'common.not_found'},
        status: 404,
        contentType: _problemJson,
      );

      final failure = await _failureOf(_dio(adapter)) as ApiProblem;

      expect(failure.extensions, isEmpty);
    });
  });

  group('session end reporting (C1-2, R2-2)', () {
    late _RecordingReporter reporter;
    late FakeSessionRefresher refresher;

    setUp(() {
      reporter = _RecordingReporter();
      refresher = FakeSessionRefresher(outcome: RefreshOutcome.refreshed);
    });

    Dio signedInDio(FakeHttpClientAdapter adapter) => createDio(
      Uri.parse('http://localhost:5080'),
      InMemoryTokenStore(accessToken: 'a', refreshToken: 'r'),
      refresher: refresher,
      sessionEndReporter: reporter,
    )..httpClientAdapter = adapter;

    Future<ApiFailure> failureOf(
      Dio dio, {
      Map<String, Object?> extra = const {},
    }) async {
      try {
        await guardApi(
          () =>
              dio.get<dynamic>('/api/v1/cart', options: Options(extra: extra)),
        );
      } on ApiFailure catch (failure) {
        return failure;
      }
      fail('Expected an ApiFailure');
    }

    FakeHttpClientAdapter answering(int status, String code) =>
        FakeHttpClientAdapter.json(
          {'title': 'حسابك موقوف', 'status': status, 'code': code},
          status: status,
          contentType: _problemJson,
        );

    test('403 customer.blocked -> blocked with the title; the caller still '
        'gets the problem', () async {
      final failure = await failureOf(
        signedInDio(answering(403, 'customer.blocked')),
      );

      expect(
        failure,
        isA<ApiProblem>().having((p) => p.code, 'code', 'customer.blocked'),
      );
      expect(reporter.ends, hasLength(1));
      expect(reporter.ends.single.reason, SessionEndReason.blocked);
      expect(reporter.ends.single.message, 'حسابك موقوف');
    });

    test('403 customer.blocked on an anonymous request is not reported '
        '(OTP verify / password login keep their own handling)', () async {
      await failureOf(
        signedInDio(answering(403, 'customer.blocked')),
        extra: const {anonymousExtraKey: true},
      );

      expect(reporter.ends, isEmpty);
    });

    test('another 403 code is not a session end', () async {
      await failureOf(signedInDio(answering(403, 'common.forbidden')));

      expect(reporter.ends, isEmpty);
    });

    test(
      '401 that survives a successful refresh -> one '
      'unauthorizedAfterRefresh (no message), request retried once',
      () async {
        final adapter = answering(401, 'common.unauthorized');

        final failure = await failureOf(signedInDio(adapter));

        expect(
          failure,
          isA<ApiProblem>().having(
            (p) => p.sessionRefresh,
            'sessionRefresh',
            RefreshOutcome.refreshed,
          ),
        );
        expect(adapter.requests, hasLength(2));
        expect(reporter.ends, hasLength(1));
        expect(
          reporter.ends.single.reason,
          SessionEndReason.unauthorizedAfterRefresh,
        );
        expect(reporter.ends.single.message, isNull);
      },
    );

    for (final outcome in [
      RefreshOutcome.sessionEnded,
      RefreshOutcome.failedTemporarily,
    ]) {
      test('401 whose refresh ${outcome.name} is not reported here (the '
          'refresher reports its own end)', () async {
        refresher.outcome = outcome;

        await failureOf(signedInDio(answering(401, 'common.unauthorized')));

        expect(reporter.ends, isEmpty);
      });
    }

    test('401 on an anonymous request is not reported', () async {
      await failureOf(
        signedInDio(answering(401, 'auth.otp_invalid')),
        extra: const {anonymousExtraKey: true},
      );

      expect(reporter.ends, isEmpty);
      expect(refresher.calls, 0);
    });

    test('without a reporter (refresh Dio) nothing is reported', () async {
      final dio = createAuthDio(Uri.parse('http://localhost:5080'))
        ..httpClientAdapter = answering(403, 'customer.blocked');

      final failure = await failureOf(dio);

      expect(failure, isA<ApiProblem>());
    });
  });
}

class _RecordingReporter implements SessionEndReporter {
  final List<SessionEnd> ends = [];

  @override
  void report(SessionEnd end) => ends.add(end);
}

const _quoteJson = {
  'lines': [
    {
      'variantId': 'v-1',
      'productId': 'p-1',
      'productName': 'لبن',
      'variantName': '١ لتر',
      'imageUrl': null,
      'quantity': 2,
      'unitPrice': 3500,
      'unitSalePrice': null,
      'lineSubtotal': 7000,
      'availability': 'Available',
      'maxPerOrder': null,
      'issue': null,
    },
  ],
  'subtotal': 7000,
  'discounts': <Object>[],
  'discountTotal': 0,
  'creditApplied': 0,
  'creditAvailable': 0,
  'deliveryFee': 684,
  'freeDeliveryThreshold': 50000,
  'freeDeliveryRemaining': 43000,
  'total': 7684,
  'minimumOrder': 5000,
  'meetsMinimumOrder': true,
  'canCheckout': true,
  'promoCode': null,
};
