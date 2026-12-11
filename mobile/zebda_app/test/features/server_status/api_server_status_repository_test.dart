import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/api/generated/zebda_api_client.dart';
import 'package:zebda_app/core/network/api_failure.dart';
import 'package:zebda_app/core/network/dio_provider.dart';
import 'package:zebda_app/features/server_status/data/api_server_status_repository.dart';

import '../../support/fakes.dart';

void main() {
  ApiServerStatusRepository repositoryWith(FakeHttpClientAdapter adapter) {
    final Dio dio = createDio(
      Uri.parse('http://localhost:5080'),
      InMemoryTokenStore(),
      refresher: FakeSessionRefresher(),
    )..httpClientAdapter = adapter;
    return ApiServerStatusRepository(ZebdaApiClient(dio));
  }

  test('maps ping JSON to ServerStatus and keeps UTC', () async {
    final adapter = FakeHttpClientAdapter.json({
      'status': 'ok',
      'serverTime': '2026-12-10T14:03:00Z',
    });

    final status = await repositoryWith(adapter).check();

    expect(status.serverTimeUtc, DateTime.utc(2026, 12, 10, 14, 3));
    expect(status.serverTimeUtc.isUtc, isTrue);
    final request = adapter.requests.single;
    expect(request.method, 'GET');
    expect(request.uri.toString(), 'http://localhost:5080/api/v1/ping');
  });

  test('converts an offset time to UTC', () async {
    final adapter = FakeHttpClientAdapter.json({
      'status': 'ok',
      'serverTime': '2026-12-10T16:03:00+02:00',
    });

    final status = await repositoryWith(adapter).check();

    expect(status.serverTimeUtc, DateTime.utc(2026, 12, 10, 14, 3));
    expect(status.serverTimeUtc.isUtc, isTrue);
  });

  test('malformed 200 body -> UnexpectedFailure', () async {
    final adapter = FakeHttpClientAdapter.json({'status': 'ok'});

    await expectLater(
      repositoryWith(adapter).check(),
      throwsA(isA<UnexpectedFailure>()),
    );
  });

  test('connection error -> NetworkFailure', () async {
    final adapter = FakeHttpClientAdapter.throwing(
      (o) => DioException.connectionError(requestOptions: o, reason: 'down'),
    );

    await expectLater(
      repositoryWith(adapter).check(),
      throwsA(isA<NetworkFailure>()),
    );
  });
}
