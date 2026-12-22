import 'session_refresher.dart';

/// Typed failure surfaced to presentation for any API call (via `guardApi`).
///
/// Presentation shows [ApiProblem.title] to users and branches on
/// [ApiProblem.code]; it never parses raw HTTP errors.
sealed class ApiFailure implements Exception {
  const ApiFailure({this.correlationId});

  /// `X-Correlation-Id` of the failed request, for support/log lookup.
  final String? correlationId;
}

/// Server returned an RFC 9457 Problem Details body (06 §1.1).
final class ApiProblem extends ApiFailure {
  const ApiProblem({
    required this.status,
    required this.code,
    required this.title,
    this.detail,
    this.traceId,
    this.errors = const {},
    this.extensions = const {},
    this.sessionRefresh,
    super.correlationId,
  });

  final int status;

  /// Stable machine code (e.g. `cart.item_out_of_stock`) for client logic.
  final String code;

  /// Arabic, safe to show to the user as-is.
  final String title;
  final String? detail;
  final String? traceId;

  /// Field-level validation messages (field -> messages).
  final Map<String, List<String>> errors;

  /// Every other top-level Problem Details member (RFC 9457 extension
  /// members), e.g. `quote` on a checkout `409`/`422`, as raw decoded JSON
  /// (maps, lists, strings, numbers). Features parse what they need with the
  /// generated DTOs. Never holds `type`, `title`, `status`, `detail`,
  /// `instance`, `code`, `traceId` or `errors`.
  final Map<String, Object?> extensions;

  /// Set on a 401 to an authenticated request after the app tried to
  /// refresh the session: [RefreshOutcome.refreshed] means the 401 survived
  /// a successful refresh (e.g. a customer pending deletion),
  /// [RefreshOutcome.failedTemporarily] that the refresh itself failed for
  /// now (offline, 5xx, 429) and the session may still be alive.
  final RefreshOutcome? sessionRefresh;

  @override
  String toString() => 'ApiProblem($status, $code)';
}

/// No usable response: connection error or connect/send/receive timeout.
final class NetworkFailure extends ApiFailure {
  const NetworkFailure({super.correlationId});

  @override
  String toString() => 'NetworkFailure()';
}

/// Anything else: non-Problem error body, unparseable JSON, cancellation,
/// or an unexpected client-side error.
final class UnexpectedFailure extends ApiFailure {
  const UnexpectedFailure({this.status, super.correlationId});

  final int? status;

  @override
  String toString() => 'UnexpectedFailure($status)';
}
