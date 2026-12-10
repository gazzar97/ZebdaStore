import '../../../core/api/generated/zebda_api_client.dart';
import '../../../core/network/helpers.dart';
import '../domain/server_status.dart';

/// [ServerStatusRepository] over the generated `GET /api/v1/ping` client.
final class ApiServerStatusRepository implements ServerStatusRepository {
  const ApiServerStatusRepository(this._client);

  final ZebdaApiClient _client;

  @override
  Future<ServerStatus> check() => guardApi(() async {
    final response = await _client.platform.ping();
    return ServerStatus(serverTimeUtc: response.serverTime.toUtc());
  });
}
