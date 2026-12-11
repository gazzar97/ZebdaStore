/// Result of a successful server reachability check.
final class ServerStatus {
  const ServerStatus({required this.serverTimeUtc});

  /// Server clock in UTC, as reported by `GET /api/v1/ping`.
  final DateTime serverTimeUtc;
}

/// Checks that the API is reachable. Throws an `ApiFailure` on failure.
abstract interface class ServerStatusRepository {
  Future<ServerStatus> check();
}
