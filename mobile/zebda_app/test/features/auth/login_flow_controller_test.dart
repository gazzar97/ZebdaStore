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
    expect(container.read(loginFlowControllerProvider), same(challenge));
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
    expect(container.read(loginFlowControllerProvider), isNull);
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
}
