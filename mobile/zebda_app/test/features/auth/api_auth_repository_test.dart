import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/auth_interceptor.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/core/platform/app_platform.dart';
import 'package:zebda_app/features/auth/data/api_auth_repository.dart';

import '../../support/fakes.dart';

final _base = Uri.parse('http://localhost:5080');

const _authResponse = {
  'accessToken': 'acc',
  'accessTokenExpiresAt': '2026-12-10T14:18:00Z',
  'refreshToken': 'ref',
  'refreshTokenExpiresAt': '2027-01-09T14:03:00+00:00',
  'customer': {
    'id': 'c-1',
    'fullName': null,
    'profileComplete': false,
    'isNew': true,
    'passwordSet': true,
  },
};

Object? _body(RequestOptions o) {
  final data = o.data;
  return data is String ? jsonDecode(data) : data;
}

void main() {
  late FakeHttpClientAdapter adapter;
  late ApiAuthRepository repository;
  late FakeSessionRefresher refresher;

  void withAdapter(FakeHttpClientAdapter a) {
    adapter = a;
    refresher = FakeSessionRefresher();
    final dio = createDio(
      _base,
      InMemoryTokenStore(accessToken: 'stored'),
      refresher: refresher,
    )..httpClientAdapter = adapter;
    repository = ApiAuthRepository(ZebdaApiClient(dio));
  }

  test('requestOtp: raw phone, anonymous, maps the challenge', () async {
    withAdapter(
      FakeHttpClientAdapter.json({
        'challengeId': 'ch-1',
        'expiresInSeconds': 300,
        'resendAfterSeconds': 60,
        'maskedPhone': '+20 100 ••• 4567',
      }),
    );

    final challenge = await repository.requestOtp('٠١٠٠ 123');

    final request = adapter.requests.single;
    expect(request.path, '/api/v1/auth/otp/request');
    expect(request.method, 'POST');
    expect(_body(request), {'phone': '٠١٠٠ 123'});
    expect(request.extra[anonymousExtraKey], isTrue);
    expect(request.headers.containsKey('Authorization'), isFalse);
    expect(challenge.challengeId, 'ch-1');
    expect(challenge.maskedPhone, '+20 100 ••• 4567');
    expect(challenge.expiresInSeconds, 300);
    expect(challenge.resendAfterSeconds, 60);
  });

  for (final (platform, wire) in [
    (AppPlatform.android, 'Android'),
    (AppPlatform.ios, 'iOS'),
  ]) {
    test('verifyOtp sends $wire and maps the session (UTC kept)', () async {
      withAdapter(FakeHttpClientAdapter.json(_authResponse));

      final session = await repository.verifyOtp(
        challengeId: 'ch-1',
        code: '123456',
        deviceId: 'dev-1',
        platform: platform,
      );

      final request = adapter.requests.single;
      expect(request.path, '/api/v1/auth/otp/verify');
      expect(_body(request), {
        'challengeId': 'ch-1',
        'code': '123456',
        'deviceId': 'dev-1',
        'platform': wire,
      });
      expect(request.extra[anonymousExtraKey], isTrue);
      expect(request.headers.containsKey('Authorization'), isFalse);
      expect(session.accessToken, 'acc');
      expect(session.refreshToken, 'ref');
      expect(
        session.accessTokenExpiresAtUtc,
        DateTime.utc(2026, 12, 10, 14, 18),
      );
      expect(session.accessTokenExpiresAtUtc.isUtc, isTrue);
      expect(session.refreshTokenExpiresAtUtc, DateTime.utc(2027, 1, 9, 14, 3));
      expect(session.refreshTokenExpiresAtUtc.isUtc, isTrue);
      expect(session.customer.id, 'c-1');
      expect(session.customer.fullName, isNull);
      expect(session.customer.profileComplete, isFalse);
      expect(session.customer.isNew, isTrue);
      expect(session.customer.passwordSet, isTrue);
      expect(session.toString(), isNot(contains('acc')));
    });
  }

  test('refresh is anonymous and sends token + device', () async {
    withAdapter(FakeHttpClientAdapter.json(_authResponse));

    await repository.refresh(refreshToken: 'r', deviceId: 'd');

    final request = adapter.requests.single;
    expect(request.path, '/api/v1/auth/token/refresh');
    expect(_body(request), {'refreshToken': 'r', 'deviceId': 'd'});
    expect(request.extra[anonymousExtraKey], isTrue);
  });

  test('logout is an authenticated POST', () async {
    withAdapter(
      FakeHttpClientAdapter(
        (_) => textResponse('', status: 204, contentType: 'text/plain'),
      ),
    );

    await repository.logout();

    final request = adapter.requests.single;
    expect(request.path, '/api/v1/auth/logout');
    expect(request.method, 'POST');
    expect(request.headers['Authorization'], 'Bearer stored');
  });

  test('Problem Details surface as ApiProblem with field errors', () async {
    withAdapter(
      FakeHttpClientAdapter.json(
        {
          'title': 'بيانات غير صحيحة',
          'status': 400,
          'code': 'common.validation_failed',
          'errors': {
            'phone': ['رقم الموبايل غير صحيح'],
          },
        },
        status: 400,
        contentType: 'application/problem+json',
      ),
    );

    await expectLater(
      repository.requestOtp('123'),
      throwsA(
        isA<ApiProblem>()
            .having((p) => p.code, 'code', 'common.validation_failed')
            .having((p) => p.errors['phone'], 'phone', [
              'رقم الموبايل غير صحيح',
            ]),
      ),
    );
  });

  group('OTP then password (P1.9)', () {
    FakeHttpClientAdapter noContent() => FakeHttpClientAdapter(
      (_) => textResponse('', status: 204, contentType: 'text/plain'),
    );

    for (final passwordSet in [true, false]) {
      test('loginOptions: raw phone, anonymous, maps $passwordSet', () async {
        withAdapter(FakeHttpClientAdapter.json({'passwordSet': passwordSet}));

        final result = await repository.loginOptions('٠١٠٠ 123');

        final request = adapter.requests.single;
        expect(request.path, '/api/v1/auth/login/options');
        expect(request.method, 'POST');
        expect(_body(request), {'phone': '٠١٠٠ 123'});
        expect(request.extra[anonymousExtraKey], isTrue);
        expect(request.headers.containsKey('Authorization'), isFalse);
        expect(result, passwordSet);
      });
    }

    for (final (platform, wire) in [
      (AppPlatform.android, 'Android'),
      (AppPlatform.ios, 'iOS'),
    ]) {
      test(
        'passwordLogin sends $wire anonymously and maps the session',
        () async {
          withAdapter(
            FakeHttpClientAdapter.json({
              ..._authResponse,
              'customer': {
                'id': 'c-2',
                'fullName': 'منى',
                'profileComplete': true,
                'isNew': false,
                'passwordSet': true,
              },
            }),
          );

          final session = await repository.passwordLogin(
            phone: ' 0100 ',
            password: ' pass٢٠٢٦ ',
            deviceId: 'dev-1',
            platform: platform,
          );

          final request = adapter.requests.single;
          expect(request.path, '/api/v1/auth/password/login');
          expect(request.method, 'POST');
          expect(_body(request), {
            'phone': ' 0100 ',
            'password': ' pass٢٠٢٦ ',
            'deviceId': 'dev-1',
            'platform': wire,
          });
          expect(request.extra[anonymousExtraKey], isTrue);
          expect(request.headers.containsKey('Authorization'), isFalse);
          expect(session.accessToken, 'acc');
          expect(session.customer.id, 'c-2');
          expect(session.customer.isNew, isFalse);
          expect(session.customer.passwordSet, isTrue);
        },
      );
    }

    test('passwordSet false is mapped from the token response', () async {
      withAdapter(
        FakeHttpClientAdapter.json({
          ..._authResponse,
          'customer': {
            'id': 'c-1',
            'fullName': null,
            'profileComplete': false,
            'isNew': true,
            'passwordSet': false,
          },
        }),
      );

      final session = await repository.refresh(
        refreshToken: 'r',
        deviceId: 'd',
      );

      expect(session.customer.passwordSet, isFalse);
    });

    test('401 auth.invalid_credentials never triggers a token refresh '
        '(AC 24)', () async {
      withAdapter(
        FakeHttpClientAdapter.json(
          {
            'title': 'رقم الموبايل أو كلمة المرور غير صحيحة',
            'status': 401,
            'code': 'auth.invalid_credentials',
          },
          status: 401,
          contentType: 'application/problem+json',
        ),
      );

      await expectLater(
        repository.passwordLogin(
          phone: '0100',
          password: 'x',
          deviceId: 'd',
          platform: AppPlatform.android,
        ),
        throwsA(
          isA<ApiProblem>()
              .having((p) => p.code, 'code', 'auth.invalid_credentials')
              .having((p) => p.status, 'status', 401),
        ),
      );
      expect(refresher.calls, 0);
      expect(adapter.requests, hasLength(1));
    });

    test(
      'setPassword: authenticated PUT without currentPassword (AC 25)',
      () async {
        withAdapter(noContent());

        await repository.setPassword(newPassword: 'new-pass-1');

        final request = adapter.requests.single;
        expect(request.path, '/api/v1/me/password');
        expect(request.method, 'PUT');
        expect(request.headers['Authorization'], 'Bearer stored');
        expect(request.extra[anonymousExtraKey], isNot(true));
        final body = _body(request)! as Map<String, Object?>;
        expect(body, {'newPassword': 'new-pass-1'});
        expect(body.containsKey('currentPassword'), isFalse);
      },
    );

    test('setPassword with currentPassword sends both', () async {
      withAdapter(noContent());

      await repository.setPassword(
        newPassword: 'new-pass-1',
        currentPassword: 'old-pass-1',
      );

      expect(_body(adapter.requests.single), {
        'newPassword': 'new-pass-1',
        'currentPassword': 'old-pass-1',
      });
    });

    test('setPassword 422 surfaces as ApiProblem', () async {
      withAdapter(
        FakeHttpClientAdapter.json(
          {
            'title': 'أدخل كلمة المرور الحالية',
            'status': 422,
            'code': 'auth.current_password_required',
          },
          status: 422,
          contentType: 'application/problem+json',
        ),
      );

      await expectLater(
        repository.setPassword(newPassword: 'new-pass-1'),
        throwsA(
          isA<ApiProblem>().having(
            (p) => p.code,
            'code',
            'auth.current_password_required',
          ),
        ),
      );
    });
  });
}
