import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/core/storage/device_id_store.dart';
import 'package:zebda_app/features/auth/data/token_refresher.dart';

import '../../support/fakes.dart';
import '../../support/mocks.dart';

class _MockDeviceIdStore extends Mock implements DeviceIdStore {}

void main() {
  late MockAuthRepository auth;
  late InMemoryTokenStore store;
  late TokenRefresher refresher;
  late int ended;
  late List<SessionEnd> ends;

  setUp(() {
    auth = MockAuthRepository();
    store = InMemoryTokenStore(accessToken: 'a-old', refreshToken: 'r-old');
    refresher = TokenRefresher(
      authRepository: auth,
      tokenStore: store,
      deviceIdStore: FakeDeviceIdStore('dev-1'),
    );
    ended = 0;
    ends = [];
    refresher.sessionEnded.listen((end) {
      ended++;
      ends.add(end);
    });
  });

  tearDown(() => refresher.dispose());

  test(
    'refreshed: presents refresh token + device ID and saves the pair',
    () async {
      when(
        () => auth.refresh(refreshToken: 'r-old', deviceId: 'dev-1'),
      ).thenAnswer((_) async => testSession(access: 'a-new', refresh: 'r-new'));

      expect(await refresher.refresh(), RefreshOutcome.refreshed);
      expect(store.accessToken, 'a-new');
      expect(store.refreshToken, 'r-new');
      expect(ended, 0);
    },
  );

  test('single-flight: concurrent callers share one rotation', () async {
    final pending = Completer<void>();
    var calls = 0;
    when(
      () => auth.refresh(
        refreshToken: any(named: 'refreshToken'),
        deviceId: any(named: 'deviceId'),
      ),
    ).thenAnswer((_) async {
      calls++;
      await pending.future;
      return testSession(access: 'a-new', refresh: 'r-new');
    });

    final first = refresher.refresh();
    final second = refresher.refresh();
    pending.complete();

    expect(await Future.wait([first, second]), [
      RefreshOutcome.refreshed,
      RefreshOutcome.refreshed,
    ]);
    expect(calls, 1);

    // A later call starts a new rotation.
    await refresher.refresh();
    expect(calls, 2);
  });

  for (final (status, code, reason, message) in [
    (401, 'auth.refresh_invalid', SessionEndReason.refreshRejected, null),
    (403, 'customer.blocked', SessionEndReason.blocked, 'حسابك موقوف'),
  ]) {
    test('$code ends the session: tokens cleared, event fired', () async {
      when(
        () => auth.refresh(
          refreshToken: any(named: 'refreshToken'),
          deviceId: any(named: 'deviceId'),
        ),
      ).thenThrow(ApiProblem(status: status, code: code, title: 'حسابك موقوف'));

      expect(await refresher.refresh(), RefreshOutcome.sessionEnded);
      expect(store.accessToken, isNull);
      expect(store.refreshToken, isNull);
      expect(ended, 1);
      expect(ends.single.reason, reason);
      expect(ends.single.message, message, reason: 'title only when blocked');
    });
  }

  test('no refresh token ends the session without calling the API', () async {
    store.refreshToken = null;

    expect(await refresher.refresh(), RefreshOutcome.sessionEnded);
    expect(store.accessToken, isNull);
    expect(ended, 1);
    expect(ends.single.reason, SessionEndReason.refreshRejected);
    verifyNever(
      () => auth.refresh(
        refreshToken: any(named: 'refreshToken'),
        deviceId: any(named: 'deviceId'),
      ),
    );
  });

  for (final failure in <ApiFailure>[
    const NetworkFailure(),
    const UnexpectedFailure(status: 500),
    const ApiProblem(status: 500, code: 'common.internal_error', title: 't'),
  ]) {
    test('$failure is temporary: tokens kept', () async {
      when(
        () => auth.refresh(
          refreshToken: any(named: 'refreshToken'),
          deviceId: any(named: 'deviceId'),
        ),
      ).thenThrow(failure);

      expect(await refresher.refresh(), RefreshOutcome.failedTemporarily);
      expect(store.accessToken, 'a-old');
      expect(store.refreshToken, 'r-old');
      expect(ended, 0);
    });
  }

  test('keystore failure is temporary', () async {
    final devices = _MockDeviceIdStore();
    when(devices.getOrCreate).thenThrow(StateError('keystore'));
    final r = TokenRefresher(
      authRepository: auth,
      tokenStore: store,
      deviceIdStore: devices,
    );

    expect(await r.refresh(), RefreshOutcome.failedTemporarily);
    expect(store.refreshToken, 'r-old');
    await r.dispose();
  });

  test('a failing save is temporary', () async {
    final failing = _FailingSaveStore();
    final r = TokenRefresher(
      authRepository: auth,
      tokenStore: failing,
      deviceIdStore: FakeDeviceIdStore(),
    );
    when(
      () => auth.refresh(
        refreshToken: any(named: 'refreshToken'),
        deviceId: any(named: 'deviceId'),
      ),
    ).thenAnswer((_) async => testSession());

    expect(await r.refresh(), RefreshOutcome.failedTemporarily);
    await r.dispose();
  });

  group('report (SessionEndReporter)', () {
    for (final end in const [
      SessionEnd(SessionEndReason.blocked, message: 'حسابك موقوف'),
      SessionEnd(SessionEndReason.unauthorizedAfterRefresh),
    ]) {
      test('${end.reason.name}: tokens cleared, the same end fired', () async {
        refresher.report(end);
        await Future<void>.delayed(Duration.zero);

        expect(store.accessToken, isNull);
        expect(store.refreshToken, isNull);
        expect(ends, [same(end)]);
      });
    }

    test(
      'a report after dispose clears the tokens and does not throw',
      () async {
        final r = TokenRefresher(
          authRepository: auth,
          tokenStore: store,
          deviceIdStore: FakeDeviceIdStore(),
        );
        await r.dispose();

        r.report(const SessionEnd(SessionEndReason.blocked));
        await Future<void>.delayed(Duration.zero);

        expect(store.refreshToken, isNull);
      },
    );
  });
}

class _FailingSaveStore extends InMemoryTokenStore {
  _FailingSaveStore() : super(refreshToken: 'r');

  @override
  Future<void> save({
    required String accessToken,
    required String refreshToken,
  }) => Future.error(StateError('keystore'));
}
