import 'dart:async';

import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/api/generated/zebda_api_client.dart';
import '../../../core/network/api_failure.dart';
import '../../../core/network/dio_provider.dart';
import '../../../core/network/problem_details_interceptor.dart';
import '../../../core/network/session_refresher.dart';
import '../../../core/storage/device_id_store.dart';
import '../../../core/storage/token_store.dart';
import '../domain/auth_repository.dart';
import 'api_auth_repository.dart';

part 'token_refresher.g.dart';

/// Single-flight refresh-token rotation (06 §2.1, D-031), and the app's
/// [SessionEndReporter].
///
/// Concurrent callers await the same rotation, so a refresh token is never
/// presented twice (a reused token revokes the whole family). When the
/// session is over (refresh rejected, customer blocked, or a `401` after a
/// successful refresh reported by the network layer), tokens are cleared
/// and [sessionEnded] fires with the reason; the device ID is kept.
final class TokenRefresher implements SessionRefresher, SessionEndReporter {
  TokenRefresher({
    required this._authRepository,
    required this._tokenStore,
    required this._deviceIdStore,
  });

  final AuthRepository _authRepository;
  final TokenStore _tokenStore;
  final DeviceIdStore _deviceIdStore;
  final _sessionEnded = StreamController<SessionEnd>.broadcast(sync: true);

  Future<RefreshOutcome>? _inFlight;

  /// Fires after the tokens were cleared because the session ended.
  Stream<SessionEnd> get sessionEnded => _sessionEnded.stream;

  @override
  Future<RefreshOutcome> refresh() =>
      _inFlight ??= _rotate().whenComplete(() => _inFlight = null);

  /// Called by the network layer (`ProblemDetailsInterceptor`) for a signed-in
  /// request answered `403 customer.blocked` or `401` after a refresh.
  @override
  void report(SessionEnd end) => unawaited(_endSession(end));

  Future<RefreshOutcome> _rotate() async {
    final String? refreshToken;
    final String deviceId;
    try {
      refreshToken = await _tokenStore.readRefreshToken();
      deviceId = await _deviceIdStore.getOrCreate();
    } on Object {
      // Keystore trouble: keep whatever is stored and let the caller fail.
      return RefreshOutcome.failedTemporarily;
    }
    if (refreshToken == null || refreshToken.isEmpty) {
      return _endSession(const SessionEnd(SessionEndReason.refreshRejected));
    }

    final AuthSession session;
    try {
      session = await _authRepository.refresh(
        refreshToken: refreshToken,
        deviceId: deviceId,
      );
    } on ApiProblem catch (problem) {
      if (problem.code == ProblemDetailsInterceptor.customerBlockedCode) {
        return _endSession(
          SessionEnd(SessionEndReason.blocked, message: problem.title),
        );
      }
      if (problem.code == 'auth.refresh_invalid' || problem.status == 401) {
        return _endSession(const SessionEnd(SessionEndReason.refreshRejected));
      }
      return RefreshOutcome.failedTemporarily;
    } on ApiFailure {
      return RefreshOutcome.failedTemporarily;
    }

    try {
      await _tokenStore.save(
        accessToken: session.accessToken,
        refreshToken: session.refreshToken,
      );
    } on Object {
      return RefreshOutcome.failedTemporarily;
    }
    return RefreshOutcome.refreshed;
  }

  Future<RefreshOutcome> _endSession(SessionEnd end) async {
    try {
      await _tokenStore.clear();
    } on Object {
      // Nothing more can be done; the session is treated as ended anyway.
    }
    if (!_sessionEnded.isClosed) {
      _sessionEnded.add(end);
    }
    return RefreshOutcome.sessionEnded;
  }

  Future<void> dispose() => _sessionEnded.close();
}

@Riverpod(keepAlive: true)
TokenRefresher tokenRefresher(Ref ref) {
  final refresher = TokenRefresher(
    authRepository: ApiAuthRepository(
      ZebdaApiClient(ref.watch(authDioProvider)),
    ),
    tokenStore: ref.watch(tokenStoreProvider),
    deviceIdStore: ref.watch(deviceIdStoreProvider),
  );
  ref.onDispose(refresher.dispose);
  return refresher;
}
