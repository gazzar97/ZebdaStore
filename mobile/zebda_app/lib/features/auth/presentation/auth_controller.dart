import 'dart:async';

import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/network/api_failure.dart';
import '../../../core/network/session_refresher.dart';
import '../../../core/storage/token_store.dart';
import '../../profile/domain/profile.dart';
import '../../profile/presentation/profile_providers.dart';
import '../data/token_refresher.dart';
import '../domain/auth_repository.dart';
import '../domain/auth_state.dart';
import 'auth_providers.dart';

part 'auth_controller.g.dart';

/// The customer session (drives the router through `authRedirect`).
///
/// Starts as [AuthUnknown]; the splash screen (M01) calls [bootstrap].
/// Never decides profile completeness itself: it mirrors the API.
@Riverpod(keepAlive: true)
class AuthController extends _$AuthController {
  Future<void>? _bootstrapping;

  @override
  AuthState build() {
    final subscription = ref
        .watch(tokenRefresherProvider)
        .sessionEnded
        .listen((_) => sessionEnded());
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
  /// device ID is kept.
  Future<void> logout() async {
    try {
      await ref.read(authRepositoryProvider).logout();
    } on ApiFailure {
      // Best-effort: the refresh token expires server-side anyway.
    }
    await _clearTokens();
    state = const Unauthenticated(signedOut: true);
  }

  /// `DELETE /me` answered 202 (the API already revoked every token).
  Future<void> accountDeleted() async {
    await _clearTokens();
    state = const Unauthenticated(signedOut: true);
  }

  /// The API ended the session (refresh token invalid/reused, or blocked).
  /// The user continues as a guest; a customer-only screen goes to Home.
  void sessionEnded() {
    unawaited(_clearTokens());
    state = const Unauthenticated(signedOut: true);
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

  Future<void> _clearTokens() async {
    try {
      await _tokenStore.clear();
    } on Object {
      // Nothing else to do; the state still becomes signed out.
    }
  }
}
