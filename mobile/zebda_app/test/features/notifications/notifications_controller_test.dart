import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:mocktail/mocktail.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/features/auth/domain/auth_state.dart';
import 'package:zebda_app/features/auth/presentation/auth_controller.dart';
import 'package:zebda_app/features/notifications/domain/notifications.dart';
import 'package:zebda_app/features/notifications/presentation/notifications_controller.dart';

import '../../support/notifications_fakes.dart';

/// Auth session driven by the test.
class _FakeAuth extends AuthController {
  _FakeAuth(this._initial);

  final AuthState _initial;

  @override
  AuthState build() => _initial;

  void emit(AuthState next) => state = next;
}

const _customer = Authenticated(
  customerId: 'c-1',
  profileComplete: true,
  passwordSet: true,
);

/// P4 C4: the inbox is customer-only (D4), resets on sign-out, refreshes on
/// demand and after marking, and never retries a failure by itself.
void main() {
  late MockNotificationsRepository repository;
  late _FakeAuth auth;
  late ProviderContainer container;

  setUpAll(() => registerFallbackValue(<String>[]));

  setUp(() => repository = MockNotificationsRepository());

  void make({AuthState initial = _customer}) {
    auth = _FakeAuth(initial);
    container = ProviderContainer(
      overrides: [
        authControllerProvider.overrideWith(() => auth),
        notificationsRepositoryProvider.overrideWithValue(repository),
      ],
    );
    addTearDown(container.dispose);
    final sub = container.listen(notificationsControllerProvider, (_, _) {});
    addTearDown(sub.close);
  }

  NotificationsController notifier() =>
      container.read(notificationsControllerProvider.notifier);
  AsyncValue<NotificationsInbox> read() =>
      container.read(notificationsControllerProvider);
  Future<NotificationsInbox> loaded() =>
      container.read(notificationsControllerProvider.future);

  test('a customer: loads the inbox', () async {
    stubNotifications(repository, testInbox());
    make();

    final inbox = await loaded();

    expect(inbox.unreadCount, 1);
    expect(inbox.items.map((n) => n.id), ['n-1', 'n-2']);
    verify(() => repository.list()).called(1);
  });

  for (final (name, state) in <(String, AuthState)>[
    ('a guest', const Unauthenticated()),
    ('the splash', const AuthUnknown()),
    (
      'an incomplete profile',
      const Authenticated(
        customerId: 'c-1',
        profileComplete: false,
        passwordSet: true,
      ),
    ),
    (
      'no password yet',
      const Authenticated(
        customerId: 'c-1',
        profileComplete: true,
        passwordSet: false,
      ),
    ),
    (
      'a pending password reset',
      const Authenticated(
        customerId: 'c-1',
        profileComplete: true,
        passwordSet: true,
        passwordResetPending: true,
      ),
    ),
  ]) {
    test('$name: empty inbox and no request; refresh does nothing', () async {
      stubNotifications(repository, testInbox());
      make(initial: state);

      expect(await loaded(), same(NotificationsInbox.empty));
      await notifier().refresh();
      expect(read().value, same(NotificationsInbox.empty));
      verifyNever(() => repository.list());
    });
  }

  test('sign-out resets to empty; signing in again loads', () async {
    stubNotifications(repository, testInbox());
    make();
    await loaded();

    auth.emit(const Unauthenticated(signedOut: true));
    expect(await loaded(), same(NotificationsInbox.empty));

    auth.emit(_customer);
    expect((await loaded()).unreadCount, 1);
    verify(() => repository.list()).called(2);
  });

  test('another customer: the inbox reloads', () async {
    stubNotifications(repository, testInbox());
    make();
    await loaded();

    auth.emit(
      const Authenticated(
        customerId: 'c-2',
        profileComplete: true,
        passwordSet: true,
      ),
    );
    await loaded();

    verify(() => repository.list()).called(2);
  });

  test('an unrelated auth change (same customer) does not reload', () async {
    stubNotifications(repository, testInbox());
    make();
    await loaded();

    auth.emit(
      const Authenticated(
        customerId: 'c-1',
        profileComplete: true,
        passwordSet: true,
        fullName: 'منى',
      ),
    );
    await loaded();

    verify(() => repository.list()).called(1);
  });

  test('refresh loads again', () async {
    stubNotifications(repository, testInbox());
    make();
    await loaded();
    when(() => repository.list()).thenAnswer(
      (_) async => const NotificationsInbox(items: [], unreadCount: 0),
    );

    await notifier().refresh();

    expect(read().value!.unreadCount, 0);
    verify(() => repository.list()).called(2);
  });

  test('markRead sends {ids: [id]} then refreshes', () async {
    stubNotifications(repository, testInbox());
    make();
    await loaded();

    await notifier().markRead('n-1');

    verify(() => repository.markRead(['n-1'])).called(1);
    verify(() => repository.list()).called(2);
  });

  test('markAllRead sends {all: true} then refreshes', () async {
    stubNotifications(repository, testInbox());
    make();
    await loaded();

    await notifier().markAllRead();

    verify(() => repository.markAllRead()).called(1);
    verify(() => repository.list()).called(2);
  });

  test('a failed marking throws and does not refresh', () async {
    stubNotifications(repository, testInbox());
    when(() => repository.markAllRead()).thenThrow(const NetworkFailure());
    make();
    await loaded();

    await expectLater(notifier().markAllRead(), throwsA(isA<NetworkFailure>()));

    verify(() => repository.list()).called(1);
    expect(read().value!.unreadCount, 1);
  });

  test('a failure is the error state, never retried automatically', () async {
    when(() => repository.list()).thenThrow(const UnexpectedFailure());
    make();

    await expectLater(loaded(), throwsA(isA<UnexpectedFailure>()));
    await Future<void>.delayed(const Duration(seconds: 1));

    expect(read().error, isA<UnexpectedFailure>());
    verify(() => repository.list()).called(1);
  });

  test('a 403 is the error state; refresh recovers and never throws', () async {
    when(() => repository.list()).thenThrow(
      const ApiProblem(status: 403, code: 'profile.incomplete', title: 't'),
    );
    make();
    await expectLater(loaded(), throwsA(isA<ApiProblem>()));

    await notifier().refresh();
    expect(read().hasError, isTrue);

    when(() => repository.list()).thenAnswer((_) async => testInbox());
    await notifier().refresh();

    expect(read().value!.unreadCount, 1);
  });

  group('single-flight refresh (P4 C5, C4 review suggestion 3)', () {
    test('overlapping calls share one load plus one trailing load', () async {
      stubNotifications(repository, testInbox());
      make();
      await loaded();
      clearInteractions(repository);
      final gates = <Completer<NotificationsInbox>>[];
      when(() => repository.list()).thenAnswer((_) {
        final gate = Completer<NotificationsInbox>();
        gates.add(gate);
        return gate.future;
      });

      // Push receipt, app resume and M21 opening at once.
      final calls = [notifier().refresh(), notifier().refresh()];
      calls.add(notifier().refresh());
      await Future<void>.delayed(Duration.zero);
      expect(gates, hasLength(1));

      gates.single.complete(testInbox());
      await Future<void>.delayed(Duration.zero);
      expect(gates, hasLength(2), reason: 'one trailing load');
      gates.last.complete(const NotificationsInbox(items: [], unreadCount: 0));
      await Future.wait(calls);

      verify(() => repository.list()).called(2);
      expect(read().value!.unreadCount, 0);
    });

    test('a call after the load finished starts a new load', () async {
      stubNotifications(repository, testInbox());
      make();
      await loaded();

      await notifier().refresh();
      await notifier().refresh();

      verify(() => repository.list()).called(3);
    });

    test('sign-out during a load stops the trailing load', () async {
      stubNotifications(repository, testInbox());
      make();
      await loaded();
      clearInteractions(repository);
      final gate = Completer<NotificationsInbox>();
      when(() => repository.list()).thenAnswer((_) => gate.future);

      final first = notifier().refresh();
      final second = notifier().refresh();
      auth.emit(const Unauthenticated(signedOut: true));
      gate.complete(testInbox());
      await Future.wait([first, second]);

      expect(read().value, same(NotificationsInbox.empty));
      verify(() => repository.list()).called(1);
    });
  });
}
