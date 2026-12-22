import 'dart:async';

import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/network/api_failure.dart';
import '../../../core/network/session_refresher.dart';
import '../../../core/push/push_messaging.dart';
import '../../../core/storage/token_store.dart';
import '../../profile/data/profile_repository_provider.dart';
import '../../profile/domain/profile.dart';
import '../data/token_refresher.dart';
import '../domain/auth_repository.dart';
import '../domain/auth_state.dart';
import 'auth_providers.dart';

part 'auth_controller.g.dart';

/// The customer session (drives the router through `authRedirect`).
///
/// Starts as [AuthUnknown]; the splash screen (M01) calls [bootstrap].
/// Never decides profile completeness itself: it mirrors the API.
///
/// Every session end also deletes the push token, best effort
/// ([PushMessaging.deleteToken]; 07 "P4 scope", push).
@Riverpod(keepAlive: true)
class AuthController extends _$AuthController {
  Future<void>? _bootstrapping;

  /// Set while [logout] or [accountDeleted] runs: a session end reported
  /// meanwhile (e.g. the logout call itself answered 401 after a refresh)
  /// is the same end.
  bool _ending = false;

  /// Upper bound for [PushMessaging.deleteToken] before logout goes on.
  static const pushTokenDeleteTimeout = Duration(seconds: 2);

  @override
  AuthState build() {
    final subscription = ref
        .watch(tokenRefresherProvider)
        .sessionEnded
        .listen(sessionEnded);
    ref.onDispose(subscription.cancel);
    return const AuthUnknown();
  }

  TokenStore get _tokenStore => ref.read(tokenStoreProvider);

  /// M01: decides the initial state. Concurrent calls share one run.
  Future<void> bootstrap() =>
      _bootstrapping ??= _bootstrap().whenComplete(() => _bootstrapping = null);

  Future<void> _bootstrap() async {
    state = const AuthUnknown();

    final String? refreshToken;
    try {
      refreshToken = await _tokenStore.readRefreshToken();
    } on Object {
      // Unreadable keystore: start over with a fresh login.
      await _clearTokens();
      state = const Unauthenticated();
      return;
    }
    if (refreshToken == null || refreshToken.isEmpty) {
      await _clearTokens();
      state = const Unauthenticated();
      return;
    }

    try {
      final me = await ref.read(profileRepositoryProvider).getMe();
      // Reset mode (forgot password) is never restored on restart.
      state = Authenticated(
        customerId: me.id,
        profileComplete: me.profileComplete,
        passwordSet: me.passwordSet,
        fullName: me.fullName,
      );
    } on ApiProblem catch (problem) {
      if (_refreshFailedForNow(problem)) {
        // GetMe 401 -> refresh failed (offline, 5xx, 429): the session may
        // still be alive, so keep the tokens and let the splash retry.
        state = AuthUnknown(
          failure: NetworkFailure(correlationId: problem.correlationId),
        );
      } else if (_endsSession(problem)) {
        // Refresh token invalid/reused (the refresher already cleared it),
        // blocked, or a 401 that survived a successful refresh (e.g. a
        // customer pending deletion): sign out instead of retrying forever.
        await _clearTokens();
        unawaited(_deletePushToken());
        state = const Unauthenticated();
      } else {
        state = AuthUnknown(failure: problem);
      }
    } on ApiFailure catch (failure) {
      // Offline or unexpected: keep the tokens, the splash offers a retry.
      state = AuthUnknown(failure: failure);
    }
  }

  /// OTP verified or password login succeeded: stores the token pair,
  /// then signs in. [passwordReset] is set after an OTP sign-in started
  /// from "forgot password": a customer who has a password must then
  /// create a new one (M03a in reset mode).
  Future<void> signedIn(
    AuthSession session, {
    bool passwordReset = false,
  }) async {
    await _tokenStore.save(
      accessToken: session.accessToken,
      refreshToken: session.refreshToken,
    );
    state = Authenticated(
      customerId: session.customer.id,
      profileComplete: session.customer.profileComplete,
      passwordSet: session.customer.passwordSet,
      fullName: session.customer.fullName,
      passwordResetPending: passwordReset && session.customer.passwordSet,
    );
  }

  /// `PUT /me/password` succeeded (M03a): the router moves on.
  void passwordSaved() {
    if (state case final Authenticated current) {
      state = Authenticated(
        customerId: current.customerId,
        profileComplete: current.profileComplete,
        passwordSet: true,
        fullName: current.fullName,
      );
    }
  }

  /// `PUT /me` succeeded: completeness, name and password state as returned
  /// by the API; a pending reset is kept.
  void profileUpdated(Me me) {
    if (state case final Authenticated current) {
      state = Authenticated(
        customerId: me.id,
        profileComplete: me.profileComplete,
        passwordSet: me.passwordSet,
        fullName: me.fullName,
        passwordResetPending: current.passwordResetPending,
      );
    }
  }

  /// Revokes the session best-effort; tokens are always cleared and the
  /// device ID is kept. The push token is deleted first (best effort,
  /// bounded by [pushTokenDeleteTimeout]) so no push reaches the device
  /// after sign-out even if the API call fails.
  Future<void> logout() => _endingSession(() async {
    await _deletePushToken();
    try {
      await ref.read(authRepositoryProvider).logout();
    } on ApiFailure {
      // Best-effort: the refresh token expires server-side anyway.
    }
    await _clearTokens();
    state = const Unauthenticated(signedOut: true);
  });

  /// `DELETE /me` answered 202 (the API already revoked every token).
  Future<void> accountDeleted() => _endingSession(() async {
    unawaited(_deletePushToken());
    await _clearTokens();
    state = const Unauthenticated(signedOut: true);
  });

  /// The API ended the session ([SessionEnd] from the refresher or the
  /// network layer: refresh rejected, blocked, `401` after a refresh). The
  /// user continues as a guest; a customer-only screen goes to Home, and a
  /// blocked customer sees [SessionEnd.message] once
  /// ([Unauthenticated.notice]).
  ///
  /// Ignored while the state is [AuthUnknown] (bootstrap decides), already
  /// [Unauthenticated] (parallel failures end the session once) or while
  /// [logout]/[accountDeleted] runs.
  void sessionEnded(SessionEnd end) {
    if (_ending || state is AuthUnknown || state is Unauthenticated) {
      return;
    }
    unawaited(_clearTokens());
    unawaited(_deletePushToken());
    state = Unauthenticated(signedOut: true, notice: end.message);
  }

  /// F6: the one redirect after a session end has happened (a guest-open
  /// route is shown), so customer-only routes go through login again.
  /// Called by the router; no-op unless the state is
  /// `Unauthenticated(signedOut: true)`.
  void acknowledgeSignedOut() {
    if (state case Unauthenticated(signedOut: true)) {
      state = const Unauthenticated();
    }
  }

  /// A 401 whose session refresh failed only temporarily (see
  /// [ApiProblem.sessionRefresh]); tokens are still stored.
  static bool _refreshFailedForNow(ApiProblem problem) =>
      problem.sessionRefresh == RefreshOutcome.failedTemporarily;

  static bool _endsSession(ApiProblem problem) =>
      problem.status == 401 ||
      problem.code == 'auth.refresh_invalid' ||
      problem.code == 'customer.blocked' ||
      problem.code == 'common.unauthorized';

  Future<void> _endingSession(Future<void> Function() end) async {
    _ending = true;
    try {
      await end();
    } finally {
      _ending = false;
    }
  }

  /// Best effort: errors are swallowed and a slow SDK is cut off after
  /// [pushTokenDeleteTimeout]; sign-out never waits longer or fails.
  Future<void> _deletePushToken() async {
    try {
      await ref
          .read(pushMessagingProvider)
          .deleteToken()
          .timeout(pushTokenDeleteTimeout);
    } on Object {
      // Push may be unavailable; the server forgets the token on logout.
    }
  }

  Future<void> _clearTokens() async {
    try {
      await _tokenStore.clear();
    } on Object {
      // Nothing else to do; the state still becomes signed out.
    }
  }
}
