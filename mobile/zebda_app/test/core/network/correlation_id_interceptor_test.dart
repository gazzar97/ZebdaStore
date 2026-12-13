import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/network/correlation_id_interceptor.dart';
import 'package:zebda_app/core/network/dio_provider.dart';

import '../../support/fakes.dart';

final _uuidV4 = RegExp(
  r'^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$',
);

void main() {
  late FakeHttpClientAdapter adapter;
  late Dio dio;

  setUp(() {
    adapter = FakeHttpClientAdapter.json({'status': 'ok'});
    dio = createDio(
      Uri.parse('http://localhost:5080'),
      InMemoryTokenStore(),
      refresher: FakeSessionRefresher(),
    )..httpClientAdapter = adapter;
  });

  test('app Dio adds a UUID v4 X-Correlation-Id to every request', () async {
    await dio.get<dynamic>('/a');
    await dio.get<dynamic>('/b');

    final ids = [
      for (final r in adapter.requests) r.headers[correlationIdHeader],
    ];
    expect(ids, hasLength(2));
    for (final id in ids) {
      expect(id, isA<String>());
      expect(_uuidV4.hasMatch(id as String), isTrue, reason: id);
    }
    expect(ids[0], isNot(ids[1]));
    expect(adapter.requests.first.extra[correlationIdExtraKey], ids.first);
  });

  test('caller-supplied X-Correlation-Id is left unchanged', () async {
    await dio.get<dynamic>(
      '/a',
      options: Options(headers: {correlationIdHeader: 'my-id.1'}),
    );

    final request = adapter.requests.single;
    expect(request.headers[correlationIdHeader], 'my-id.1');
    expect(request.extra[correlationIdExtraKey], 'my-id.1');
  });

  test('uses the injected generator', () async {
    final plain = Dio()
      ..httpClientAdapter = adapter
      ..interceptors.add(CorrelationIdInterceptor(idGenerator: () => 'fixed'));

    await plain.get<dynamic>('http://localhost/x');

    expect(adapter.requests.single.headers[correlationIdHeader], 'fixed');
  });
}
