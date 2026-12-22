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

/// Why the API ended the customer session during this app run.
enum SessionEndReason {
  /// The refresh token was rejected (`401 auth.refresh_invalid`, reused or
  /// missing). Ends silently.
  refreshRejected,

  /// `403 customer.blocked` on a signed-in request or on the refresh: the
  /// API title is shown once (07 "P4 scope", sign-out).
  blocked,

  /// A `401` survived a successful refresh (e.g. a customer pending
  /// deletion, P1 R2-2). Ends silently.
  unauthorizedAfterRefresh,
}

/// A session ended by the API. [message] is the Problem Details `title` to
/// show once (only for [SessionEndReason.blocked]); `null` otherwise.
final class SessionEnd {
  const SessionEnd(this.reason, {this.message});

  final SessionEndReason reason;
  final String? message;

  @override
  String toString() => 'SessionEnd(${reason.name})';
}

/// Receives session ends detected by the network layer (a `403
/// customer.blocked` or a `401` after a successful refresh). The auth
/// feature implements it (clears tokens and signs out).
abstract interface class SessionEndReporter {
  void report(SessionEnd end);
}

/// The app's [SessionEndReporter]. Like [sessionRefresherProvider], `core`
/// does not know the implementation: the composition root overrides it with
/// the auth feature's `tokenRefresherProvider`.
@Riverpod(keepAlive: true)
SessionEndReporter sessionEndReporter(Ref ref) => throw UnimplementedError(
  'sessionEndReporterProvider must be overridden (see bootstrap.dart)',
);
