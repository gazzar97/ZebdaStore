import 'dart:async';

import 'package:fake_async/fake_async.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/features/auth/data/token_refresher.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';

import '../../support/container.dart';
import '../../support/fake_push_messaging.dart';
import '../../support/fakes.dart';
import '../../support/mocks.dart';

class _ThrowingReadStore extends InMemoryTokenStore {
  @override
  Future<String?> readRefreshToken() => Future.error(StateError('keystore'));
}

/// Cold-start guest: `signedOut` stays `false` in every bootstrap branch, so
/// a customer-only deep link still goes through login (P3.7 AC 13).
final _coldStartGuest = isA<Unauthenticated>().having(
  (s) => s.signedOut,
  'signedOut',
  isFalse,
);

void main() {
  late MockAuthRepository auth;
  late MockProfileRepository profile;
  late InMemoryTokenStore tokens;
  late ProviderContainer container;

  AuthController controller() =>
      container.read(authControllerProvider.notifier);
  AuthState state() => container.read(authControllerProvider);

  void build({InMemoryTokenStore? store}) {
    tokens = store ?? InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
    container = makeContainer(auth: auth, profile: profile, tokens: tokens);
    container.listen(authControllerProvider, (_, _) {});
  }

  setUp(() {
    auth = MockAuthRepository();
    profile = MockProfileRepository();
  });

  test('starts unknown', () {
    build();
    expect(state(), isA<AuthUnknown>());
  });

  group('bootstrap (M01)', () {
    test('no refresh token -> Unauthenticated without calling GetMe', () async {
      build(store: InMemoryTokenStore(accessToken: 'stale'));

      await controller().bootstrap();

      expect(state(), _coldStartGuest);
      expect(tokens.accessToken, isNull);
      verifyNever(() => profile.getMe());
    });

    test('unreadable keystore -> Unauthenticated', () async {
      build(store: _ThrowingReadStore());

      await controller().bootstrap();

      expect(state(), _coldStartGuest);
    });

    test('GetMe complete -> Authenticated(complete)', () async {
      build();
      when(() => profile.getMe()).thenAnswer((_) async => testMe());

      await controller().bootstrap();

      expect(
        state(),
        isA<Authenticated>()
            .having((s) => s.profileComplete, 'complete', isTrue)
            .having((s) => s.customerId, 'id', 'c-1')
            .having((s) => s.fullName, 'name', 'أحمد علي'),
      );
    });

    test('GetMe incomplete -> Authenticated(incomplete)', () async {
      build();
      when(() => profile.getMe())
          .thenAnswer((_) async => testMe(fullName: null));

      await controller().bootstrap();

      expect(
        state(),
        isA<Authenticated>().having((s) => s.profileComplete, 'c', isFalse),
      );
    });

    for (final problem in const [
      // 401 that survived a successful refresh (e.g. pending deletion).
      ApiProblem(
        status: 401,
        code: 'common.unauthorized',
        title: 't',
        sessionRefresh: RefreshOutcome.refreshed,
      ),
      // Refresh ended the session (refresher already cleared the tokens).
      ApiProblem(
        status: 401,
        code: 'common.unauthorized',
        title: 't',
        sessionRefresh: RefreshOutcome.sessionEnded,
      ),
      // 401 without any refresh attempt (no access token was sent).
      ApiProblem(status: 401, code: 'common.unauthorized', title: 't'),
      ApiProblem(status: 401, code: 'auth.refresh_invalid', title: 't'),
      ApiProblem(status: 403, code: 'customer.blocked', title: 't'),
    ]) {
      test('${problem.code} (refresh: ${problem.sessionRefresh?.name}) -> '
          'tokens cleared, Unauthenticated', () async {
        build();
        when(() => profile.getMe()).thenThrow(problem);

        await controller().bootstrap();

        expect(state(), _coldStartGuest);
        expect(tokens.accessToken, isNull);
        expect(tokens.refreshToken, isNull);
      });
    }

    test('401 whose refresh failed only temporarily keeps the tokens and '
        'stays unknown with a NetworkFailure (splash retry)', () async {
      build();
      when(() => profile.getMe()).thenThrow(
        const ApiProblem(
          status: 401,
          code: 'common.unauthorized',
          title: 't',
          sessionRefresh: RefreshOutcome.failedTemporarily,
          correlationId: 'corr-1',
        ),
      );

      await controller().bootstrap();

      expect(
        state(),
        isA<AuthUnknown>().having(
          (s) => s.failure,
          'failure',
          isA<NetworkFailure>().having(
            (f) => f.correlationId,
            'correlationId',
            'corr-1',
          ),
        ),
      );
      expect(tokens.accessToken, 'a');
      expect(tokens.refreshToken, 'r');
    });

    test('network failure stays unknown with the failure; tokens kept; '
        'retry re-runs bootstrap', () async {
      build();
      var calls = 0;
      when(() => profile.getMe()).thenAnswer((_) async {
        calls++;
        if (calls == 1) {
          throw const NetworkFailure();
        }
        return testMe();
      });

      await controller().bootstrap();
      expect(
        state(),
        isA<AuthUnknown>().having(
          (s) => s.failure,
          'failure',
          isA<NetworkFailure>(),
        ),
      );
      expect(tokens.refreshToken, 'r');

      await controller().bootstrap();
      expect(state(), isA<Authenticated>());
      expect(calls, 2);
    });

    test('server error stays unknown with the problem', () async {
      build();
      when(() => profile.getMe()).thenThrow(
        const ApiProblem(
          status: 500,
          code: 'common.internal_error',
          title: 't',
        ),
      );

      await controller().bootstrap();

      expect(
        state(),
        isA<AuthUnknown>().having((s) => s.failure, 'f', isA<ApiProblem>()),
      );
      expect(tokens.refreshToken, 'r');
    });

    test('concurrent calls share one run', () async {
      build();
      final pending = Completer<void>();
      when(() => profile.getMe()).thenAnswer((_) async {
        await pending.future;
        return testMe();
      });

      final a = controller().bootstrap();
      final b = controller().bootstrap();
      pending.complete();
      await Future.wait([a, b]);

      verify(() => profile.getMe()).called(1);
    });
  });

  test('signedIn saves both tokens and authenticates', () async {
    build(store: InMemoryTokenStore());

    await controller().signedIn(
      testSession(profileComplete: false, access: 'A', refresh: 'R'),
    );

    expect(tokens.accessToken, 'A');
    expect(tokens.refreshToken, 'R');
    expect(
      state(),
      isA<Authenticated>().having((s) => s.profileComplete, 'c', isFalse),
    );
  });

  test('profileUpdated mirrors the API completeness and name', () async {
    build(store: InMemoryTokenStore());
    await controller().signedIn(testSession());

    controller().profileUpdated(testMe(fullName: 'منى'));

    expect(
      state(),
      isA<Authenticated>()
          .having((s) => s.profileComplete, 'c', isTrue)
          .having((s) => s.fullName, 'n', 'منى'),
    );
  });

  test('profileUpdated is ignored when not signed in', () {
    build();
    controller().profileUpdated(testMe());
    expect(state(), isA<AuthUnknown>());
  });

  group('logout (AC 10)', () {
    test('calls Logout, clears tokens, keeps device ID, signed out', () async {
      final devices = FakeDeviceIdStore('dev-1');
      tokens = InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
      container = makeContainer(
        auth: auth,
        profile: profile,
        tokens: tokens,
        devices: devices,
      );
      when(() => auth.logout()).thenAnswer((_) async {});

      await container.read(authControllerProvider.notifier).logout();

      verify(() => auth.logout()).called(1);
      expect(tokens.accessToken, isNull);
      expect(tokens.refreshToken, isNull);
      expect(await devices.getOrCreate(), 'dev-1');
      expect(
        container.read(authControllerProvider),
        isA<Unauthenticated>().having((s) => s.signedOut, 'signedOut', isTrue),
      );
    });

    test('tokens are cleared even when the call fails', () async {
      build();
      when(() => auth.logout()).thenThrow(const NetworkFailure());

      await controller().logout();

      expect(tokens.accessToken, isNull);
      expect(tokens.refreshToken, isNull);
      expect(state(), isA<Unauthenticated>());
    });
  });

  test('accountDeleted clears tokens and signs out (AC 11)', () async {
    build();
    await controller().signedIn(testSession(profileComplete: true));

    await controller().accountDeleted();

    expect(tokens.refreshToken, isNull);
    expect(
      state(),
      isA<Unauthenticated>().having((s) => s.signedOut, 'signedOut', isTrue),
    );
  });

  test(
    'session ended by the refresher -> guest with signedOut (P3.7 AC 15)',
    () async {
      build();
      await controller().signedIn(testSession(profileComplete: true));
      when(
        () => auth.refresh(
          refreshToken: any(named: 'refreshToken'),
          deviceId: any(named: 'deviceId'),
        ),
      ).thenThrow(
        const ApiProblem(status: 401, code: 'auth.refresh_invalid', title: 't'),
      );

      await container.read(tokenRefresherProvider).refresh();

      expect(
        state(),
        isA<Unauthenticated>().having((s) => s.signedOut, 'signedOut', isTrue),
      );
      expect(tokens.refreshToken, isNull);
    },
  );

  group('password state (P1.9, D-055)', () {
    Authenticated current() => state() as Authenticated;

    test('signedIn without a password needs one (no reset mode)', () async {
      build(store: InMemoryTokenStore());

      await controller().signedIn(testSession(passwordSet: false));

      expect(current().passwordSet, isFalse);
      expect(current().passwordResetPending, isFalse);
      expect(current().needsPassword, isTrue);
      expect(state().isCustomer, isFalse);
    });

    test('signedIn with a password: no step, unless reset mode', () async {
      build(store: InMemoryTokenStore());

      await controller().signedIn(testSession(profileComplete: true));
      expect(current().needsPassword, isFalse);
      expect(state().isCustomer, isTrue);

      await controller().signedIn(
        testSession(profileComplete: true),
        passwordReset: true,
      );
      expect(current().passwordResetPending, isTrue);
      expect(current().needsPassword, isTrue);
      expect(state().isCustomer, isFalse);
    });

    test('reset requested for a customer without a password is just the '
        'first password', () async {
      build(store: InMemoryTokenStore());

      await controller().signedIn(
        testSession(passwordSet: false),
        passwordReset: true,
      );

      expect(current().passwordResetPending, isFalse);
      expect(current().needsPassword, isTrue);
    });

    test('passwordSaved sets the password and clears reset mode', () async {
      build(store: InMemoryTokenStore());
      await controller().signedIn(
        testSession(profileComplete: true, fullName: 'منى'),
        passwordReset: true,
      );

      controller().passwordSaved();

      expect(current().passwordSet, isTrue);
      expect(current().passwordResetPending, isFalse);
      expect(current().needsPassword, isFalse);
      expect(current().profileComplete, isTrue);
      expect(current().fullName, 'منى');
      expect(current().customerId, 'c-1');
    });

    test('passwordSaved is ignored when not signed in', () {
      build();
      controller().passwordSaved();
      expect(state(), isA<AuthUnknown>());
    });

    test(
      'profileUpdated keeps reset mode and takes passwordSet from Me',
      () async {
        build(store: InMemoryTokenStore());
        await controller().signedIn(testSession(), passwordReset: true);

        controller().profileUpdated(testMe());
        expect(current().passwordResetPending, isTrue);
        expect(current().passwordSet, isTrue);

        controller().profileUpdated(testMe(passwordSet: false));
        expect(current().passwordSet, isFalse);
      },
    );

    test('bootstrap takes passwordSet from GetMe; reset mode never restored '
        '(AC 28)', () async {
      build();
      when(() => profile.getMe())
          .thenAnswer((_) async => testMe(passwordSet: false));

      await controller().bootstrap();
      expect(current().passwordSet, isFalse);
      expect(current().passwordResetPending, isFalse);

      when(() => profile.getMe()).thenAnswer((_) async => testMe());
      await controller().bootstrap();
      expect(current().passwordSet, isTrue);
      expect(current().needsPassword, isFalse);
    });
  });

  group('session end (P4 C1: R2-2, blocked, push token, F6)', () {
    late FakePushMessaging push;

    void buildWithPush({InMemoryTokenStore? store}) {
      push = FakePushMessaging(token: 'fcm-1');
      tokens = store ?? InMemoryTokenStore(accessToken: 'a', refreshToken: 'r');
      container = makeContainer(
        auth: auth,
        profile: profile,
        tokens: tokens,
        push: push,
      );
      container.listen(authControllerProvider, (_, _) {});
    }

    Future<void> signIn() =>
        controller().signedIn(testSession(profileComplete: true));

    Future<void> settle() => Future<void>.delayed(Duration.zero);

    test('logout deletes the push token once, before POST /auth/logout '
        '(C1-3)', () async {
      buildWithPush();
      await signIn();
      var deletedBeforeLogout = -1;
      when(() => auth.logout()).thenAnswer((_) async {
        deletedBeforeLogout = push.deleteTokenCalls;
      });

      await controller().logout();

      expect(deletedBeforeLogout, 1);
      expect(push.deleteTokenCalls, 1);
      expect(tokens.refreshToken, isNull);
      expect(
        state(),
        isA<Unauthenticated>()
            .having((s) => s.signedOut, 'signedOut', isTrue)
            .having((s) => s.notice, 'notice', isNull),
      );
    });

    test('a throwing deleteToken never fails the logout', () async {
      buildWithPush();
      await signIn();
      push.deleteTokenBehaviour = () => Future.error(StateError('sdk'));
      when(() => auth.logout()).thenAnswer((_) async {});

      await controller().logout();

      verify(() => auth.logout()).called(1);
      expect(state(), isA<Unauthenticated>());
      expect(tokens.refreshToken, isNull);
    });

    test('a hanging deleteToken is cut off by the timeout', () {
      fakeAsync((async) {
        buildWithPush();
        controller().signedIn(testSession(profileComplete: true));
        async.flushMicrotasks();
        push.deleteTokenBehaviour = () => Completer<void>().future;
        when(() => auth.logout()).thenAnswer((_) async {});

        var done = false;
        controller().logout().then((_) => done = true);
        async.elapse(
          AuthController.pushTokenDeleteTimeout - const Duration(seconds: 1),
        );
        expect(done, isFalse);
        verifyNever(() => auth.logout());

        async.elapse(const Duration(seconds: 1));
        expect(done, isTrue);
        verify(() => auth.logout()).called(1);
        expect(state(), isA<Unauthenticated>());
      });
    });

    test('a session end reported while logging out is the same end (one '
        'deleteToken)', () async {
      buildWithPush();
      await signIn();
      when(() => auth.logout()).thenAnswer((_) async {
        // The logout call answered 401 after a refresh.
        container
            .read(tokenRefresherProvider)
            .report(
              const SessionEnd(SessionEndReason.unauthorizedAfterRefresh),
            );
        throw const ApiProblem(
          status: 401,
          code: 'common.unauthorized',
          title: 't',
        );
      });

      await controller().logout();
      await settle();

      expect(push.deleteTokenCalls, 1);
      expect(state(), isA<Unauthenticated>());
    });

    test('accountDeleted deletes the push token once', () async {
      buildWithPush();
      await signIn();

      await controller().accountDeleted();
      await settle();

      expect(push.deleteTokenCalls, 1);
    });

    test('refresh rejected: signed out, no notice, deleteToken once', () async {
      buildWithPush();
      await signIn();
      when(
        () => auth.refresh(
          refreshToken: any(named: 'refreshToken'),
          deviceId: any(named: 'deviceId'),
        ),
      ).thenThrow(
        const ApiProblem(status: 401, code: 'auth.refresh_invalid', title: 't'),
      );

      await container.read(tokenRefresherProvider).refresh();
      await settle();

      expect(
        state(),
        isA<Unauthenticated>()
            .having((s) => s.signedOut, 'signedOut', isTrue)
            .having((s) => s.notice, 'notice', isNull),
      );
      expect(push.deleteTokenCalls, 1);
    });

    test('blocked: signed out with the API title as notice; tokens cleared; '
        'deleteToken once; a second report is ignored', () async {
      buildWithPush();
      await signIn();
      final refresher = container.read(tokenRefresherProvider);

      refresher.report(
        const SessionEnd(SessionEndReason.blocked, message: 'حسابك موقوف'),
      );
      await settle();
      final first = state();
      refresher.report(
        const SessionEnd(SessionEndReason.blocked, message: 'حسابك موقوف'),
      );
      await settle();

      expect(
        first,
        isA<Unauthenticated>()
            .having((s) => s.signedOut, 'signedOut', isTrue)
            .having((s) => s.notice, 'notice', 'حسابك موقوف'),
      );
      expect(state(), same(first));
      expect(tokens.accessToken, isNull);
      expect(tokens.refreshToken, isNull);
      expect(push.deleteTokenCalls, 1);
    });

    test('blocked answer to the refresh itself carries the title', () async {
      buildWithPush();
      await signIn();
      when(
        () => auth.refresh(
          refreshToken: any(named: 'refreshToken'),
          deviceId: any(named: 'deviceId'),
        ),
      ).thenThrow(
        const ApiProblem(
          status: 403,
          code: 'customer.blocked',
          title: 'حسابك موقوف',
        ),
      );

      await container.read(tokenRefresherProvider).refresh();
      await settle();

      expect(
        state(),
        isA<Unauthenticated>().having((s) => s.notice, 'notice', 'حسابك موقوف'),
      );
      expect(push.deleteTokenCalls, 1);
    });

    test('401 after a successful refresh (R2-2): signed out, no notice, '
        'deleteToken once', () async {
      buildWithPush();
      await signIn();

      container
          .read(tokenRefresherProvider)
          .report(const SessionEnd(SessionEndReason.unauthorizedAfterRefresh));
      await settle();

      expect(
        state(),
        isA<Unauthenticated>()
            .having((s) => s.signedOut, 'signedOut', isTrue)
            .having((s) => s.notice, 'notice', isNull),
      );
      expect(tokens.refreshToken, isNull);
      expect(push.deleteTokenCalls, 1);
    });

    test('ignored while AuthUnknown (bootstrap decides)', () async {
      buildWithPush();

      controller().sessionEnded(
        const SessionEnd(SessionEndReason.blocked, message: 'x'),
      );
      await settle();

      expect(state(), isA<AuthUnknown>());
      expect(tokens.refreshToken, 'r');
      expect(push.deleteTokenCalls, 0);
    });

    test('ignored when already a guest', () async {
      buildWithPush(store: InMemoryTokenStore());
      await controller().bootstrap();
      final guest = state();

      controller().sessionEnded(
        const SessionEnd(SessionEndReason.blocked, message: 'x'),
      );
      await settle();

      expect(state(), same(guest));
      expect(push.deleteTokenCalls, 0);
    });

    test('bootstrap ending a stored session deletes the push token once; '
        'P1 outcome unchanged (cold-start guest)', () async {
      buildWithPush();
      when(() => profile.getMe()).thenThrow(
        const ApiProblem(
          status: 403,
          code: 'customer.blocked',
          title: 'حسابك موقوف',
        ),
      );

      await controller().bootstrap();
      await settle();

      expect(state(), _coldStartGuest);
      expect(push.deleteTokenCalls, 1);
    });

    test('bootstrap without a stored session does not touch push', () async {
      buildWithPush(store: InMemoryTokenStore());

      await controller().bootstrap();

      expect(push.deleteTokenCalls, 0);
    });

    group('acknowledgeSignedOut (F6)', () {
      test('clears signedOut and the notice after a session end', () async {
        buildWithPush();
        await signIn();
        container
            .read(tokenRefresherProvider)
            .report(const SessionEnd(SessionEndReason.blocked, message: 'm'));
        await settle();

        controller().acknowledgeSignedOut();

        expect(
          state(),
          isA<Unauthenticated>()
              .having((s) => s.signedOut, 'signedOut', isFalse)
              .having((s) => s.notice, 'notice', isNull),
        );
      });

      test('no-op when signed in, unknown or a cold-start guest', () async {
        buildWithPush(store: InMemoryTokenStore());
        controller().acknowledgeSignedOut();
        expect(state(), isA<AuthUnknown>());

        await controller().bootstrap();
        final guest = state();
        controller().acknowledgeSignedOut();
        expect(state(), same(guest));

        await signIn();
        final signedIn = state();
        controller().acknowledgeSignedOut();
        expect(state(), same(signedIn));
      });
    });
  });
}
