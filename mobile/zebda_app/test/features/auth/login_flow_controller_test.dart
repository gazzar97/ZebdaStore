import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/platform/app_platform.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/auth/presentation/login_flow_controller.dart';

import '../../support/container.dart';
import '../../support/fakes.dart';
import '../../support/mocks.dart';

void main() {
  late MockAuthRepository auth;
  late InMemoryTokenStore tokens;
  late FakeDeviceIdStore devices;
  late ProviderContainer container;

  LoginFlowController flow() =>
      container.read(loginFlowControllerProvider.notifier);

  setUpAll(registerFallbacks);

  setUp(() {
    auth = MockAuthRepository();
    tokens = InMemoryTokenStore();
    devices = FakeDeviceIdStore('dev-1');
    container = makeContainer(
      auth: auth,
      profile: MockProfileRepository(),
      tokens: tokens,
      devices: devices,
    );
  });

  test('requestOtp sends the raw input and stores the challenge', () async {
    when(() => auth.requestOtp(' 0100 123-4567 '))
        .thenAnswer((_) async => testChallenge(resendAfterSeconds: 45));

    final challenge = await flow().requestOtp(' 0100 123-4567 ');

    expect(challenge.phone, ' 0100 123-4567 ');
    final state = container.read(loginFlowControllerProvider);
    expect(state.challenge, same(challenge));
    expect(state.phone, ' 0100 123-4567 ');
    expect(challenge.forgotPassword, isFalse);
    expect(state.toString(), isNot(contains('0100')));
    expect(challenge.challengeId, 'ch-1');
    expect(challenge.maskedPhone, '+20 100 ••• 4567');
    expect(challenge.resendAfterSeconds, 45);
    expect(challenge.expiresInSeconds, 300);
    expect(challenge.toString(), isNot(contains('0100')));
  });

  test('requestOtp failure keeps the previous state', () async {
    when(() => auth.requestOtp(any())).thenThrow(
      const ApiProblem(status: 429, code: 'auth.rate_limited', title: 't'),
    );

    await expectLater(flow().requestOtp('x'), throwsA(isA<ApiProblem>()));
    final state = container.read(loginFlowControllerProvider);
    expect(state.challenge, isNull);
    expect(state.phone, isNull);
  });

  test('resend re-requests the same phone', () async {
    when(() => auth.requestOtp(any())).thenAnswer((_) async => testChallenge());
    await flow().requestOtp('01001234567');

    await flow().resend();

    verify(() => auth.requestOtp('01001234567')).called(2);
  });

  test('resend / verify without a challenge fail fast', () {
    expect(() => flow().resend(), throwsStateError);
    expect(() => flow().verify('123456'), throwsStateError);
  });

  test('verify uses the device ID and platform, then signs in', () async {
    when(() => auth.requestOtp(any())).thenAnswer((_) async => testChallenge());
    when(
      () => auth.verifyOtp(
        challengeId: 'ch-1',
        code: '123456',
        deviceId: 'dev-1',
        platform: AppPlatform.android,
      ),
    ).thenAnswer((_) async => testSession(access: 'A', refresh: 'R'));
    await flow().requestOtp('01001234567');

    await flow().verify('123456');

    expect(tokens.accessToken, 'A');
    expect(tokens.refreshToken, 'R');
    expect(container.read(authControllerProvider), isA<Authenticated>());
  });

  group('OTP then password (P1.9)', () {
    void stubVerify({bool passwordSet = true}) =>
        when(
          () => auth.verifyOtp(
            challengeId: any(named: 'challengeId'),
            code: any(named: 'code'),
            deviceId: any(named: 'deviceId'),
            platform: any(named: 'platform'),
          ),
        ).thenAnswer(
          (_) async =>
              testSession(profileComplete: true, passwordSet: passwordSet),
        );

    Authenticated session() =>
        container.read(authControllerProvider) as Authenticated;

    test('checkPhone asks login/options and keeps the typed phone', () async {
      when(() => auth.requestOtp(any()))
          .thenAnswer((_) async => testChallenge());
      await flow().requestOtp('old');
      when(() => auth.loginOptions(' 0100 ')).thenAnswer((_) async => true);

      expect(await flow().checkPhone(' 0100 '), isTrue);

      final state = container.read(loginFlowControllerProvider);
      expect(state.phone, ' 0100 ');
      // A previous challenge is dropped.
      expect(state.challenge, isNull);
      verifyNever(() => auth.requestOtp(' 0100 '));
    });

    test('checkPhone false; failure keeps the previous state', () async {
      when(() => auth.loginOptions('a')).thenAnswer((_) async => false);
      expect(await flow().checkPhone('a'), isFalse);
      expect(container.read(loginFlowControllerProvider).phone, 'a');

      when(() => auth.loginOptions('b')).thenThrow(const NetworkFailure());
      await expectLater(flow().checkPhone('b'), throwsA(isA<NetworkFailure>()));
      expect(container.read(loginFlowControllerProvider).phone, 'a');
    });

    test('requestOtp(forgotPassword) and resend keep the flag', () async {
      when(() => auth.requestOtp(any()))
          .thenAnswer((_) async => testChallenge());

      final first = await flow().requestOtp('0100', forgotPassword: true);
      expect(first.forgotPassword, isTrue);
      expect(first.toString(), isNot(contains('0100')));

      final again = await flow().resend();
      expect(again.forgotPassword, isTrue);
      expect(
        container.read(loginFlowControllerProvider).challenge?.forgotPassword,
        isTrue,
      );
      verify(() => auth.requestOtp('0100')).called(2);
    });

    test('verify after forgot password signs in in reset mode', () async {
      when(() => auth.requestOtp(any()))
          .thenAnswer((_) async => testChallenge());
      stubVerify();
      await flow().requestOtp('0100', forgotPassword: true);

      await flow().verify('123456');

      expect(session().passwordResetPending, isTrue);
      expect(session().needsPassword, isTrue);
    });

    test('verify without forgot password: no reset mode', () async {
      when(() => auth.requestOtp(any()))
          .thenAnswer((_) async => testChallenge());
      stubVerify();
      await flow().requestOtp('0100');

      await flow().verify('123456');

      expect(session().passwordResetPending, isFalse);
      expect(session().needsPassword, isFalse);
    });

    test('passwordLogin sends the kept phone, the password as typed, the '
        'device ID and platform, then signs in', () async {
      when(() => auth.loginOptions(any())).thenAnswer((_) async => true);
      when(
        () => auth.passwordLogin(
          phone: '01001234567',
          password: ' pass٢٠٢٦word ',
          deviceId: 'dev-1',
          platform: AppPlatform.android,
        ),
      ).thenAnswer(
        (_) async =>
            testSession(profileComplete: true, access: 'PA', refresh: 'PR'),
      );
      await flow().checkPhone('01001234567');

      await flow().passwordLogin(' pass٢٠٢٦word ');

      expect(tokens.accessToken, 'PA');
      expect(tokens.refreshToken, 'PR');
      expect(session().passwordSet, isTrue);
      expect(session().passwordResetPending, isFalse);
    });

    test('passwordLogin failure keeps the session signed out', () async {
      when(() => auth.loginOptions(any())).thenAnswer((_) async => true);
      when(
        () => auth.passwordLogin(
          phone: any(named: 'phone'),
          password: any(named: 'password'),
          deviceId: any(named: 'deviceId'),
          platform: any(named: 'platform'),
        ),
      ).thenThrow(
        const ApiProblem(
          status: 401,
          code: 'auth.invalid_credentials',
          title: 't',
        ),
      );
      await flow().checkPhone('0100');

      await expectLater(
        flow().passwordLogin('wrong'),
        throwsA(isA<ApiProblem>()),
      );
      expect(tokens.accessToken, isNull);
      expect(
        container.read(authControllerProvider),
        isNot(isA<Authenticated>()),
      );
    });

    test('passwordLogin without a phone fails fast', () {
      expect(() => flow().passwordLogin('x'), throwsStateError);
    });
  });
}
