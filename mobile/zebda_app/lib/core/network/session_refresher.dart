import 'package:riverpod_annotation/riverpod_annotation.dart';

part 'session_refresher.g.dart';

/// Result of one refresh-token rotation attempt.
enum RefreshOutcome {
  /// New token pair stored.
  refreshed,

  /// The session is over (refresh token missing/invalid/reused, or the
  /// customer is blocked); tokens were cleared.
  sessionEnded,

  /// Network or server trouble; tokens kept, the caller may try later.
  failedTemporarily,
}

/// Rotates the refresh token. Implementations must be single-flight:
/// concurrent callers share one in-flight rotation (06 §2.1, no grace
/// period for reused refresh tokens).
abstract interface class SessionRefresher {
  Future<RefreshOutcome> refresh();
}

/// The app's [SessionRefresher]. `core` does not know the implementation:
/// the composition root (`bootstrap.dart`, tests) overrides this provider
/// with the auth feature's `tokenRefresherProvider`.
@Riverpod(keepAlive: true)
SessionRefresher sessionRefresher(Ref ref) => throw UnimplementedError(
  'sessionRefresherProvider must be overridden (see bootstrap.dart)',
);
