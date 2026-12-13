import 'dart:async';
import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:zebda_app/core/network/session_refresher.dart';
import 'package:zebda_app/core/storage/device_id_store.dart';
import 'package:zebda_app/core/storage/token_store.dart';
import 'package:zebda_app/core/time/ticker.dart';

/// In-memory [TokenStore] for tests.
class InMemoryTokenStore implements TokenStore {
  InMemoryTokenStore({this.accessToken, this.refreshToken});

  String? accessToken;
  String? refreshToken;

  @override
  Future<String?> readAccessToken() async => accessToken;

  @override
  Future<String?> readRefreshToken() async => refreshToken;

  @override
  Future<void> save({
    required String accessToken,
    required String refreshToken,
  }) async {
    this.accessToken = accessToken;
    this.refreshToken = refreshToken;
  }

  @override
  Future<void> clear() async {
    accessToken = null;
    refreshToken = null;
  }
}

typedef FakeHandler = FutureOr<ResponseBody> Function(RequestOptions options);

/// [HttpClientAdapter] that never touches the network: records requests and
/// answers with [handler].
class FakeHttpClientAdapter implements HttpClientAdapter {
  FakeHttpClientAdapter(this.handler);

  /// Replies `200 application/json` with [body].
  factory FakeHttpClientAdapter.json(
    Object body, {
    int status = 200,
    Map<String, List<String>> headers = const {},
    String contentType = 'application/json; charset=utf-8',
  }) => FakeHttpClientAdapter(
    (_) => textResponse(
      jsonEncode(body),
      status: status,
      contentType: contentType,
      headers: headers,
    ),
  );

  /// Throws [error] (a [DioException] factory result) for every request.
  factory FakeHttpClientAdapter.throwing(
    DioException Function(RequestOptions options) error,
  ) => FakeHttpClientAdapter((options) => throw error(options));

  final FakeHandler handler;
  final List<RequestOptions> requests = [];

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    requests.add(options);
    return await handler(options);
  }

  @override
  void close({bool force = false}) {}
}

ResponseBody textResponse(
  String body, {
  required int status,
  required String contentType,
  Map<String, List<String>> headers = const {},
}) => ResponseBody.fromString(
  body,
  status,
  headers: {
    Headers.contentTypeHeader: [contentType],
    ...headers,
  },
);

/// [SessionRefresher] answering [outcome] and counting calls.
class FakeSessionRefresher implements SessionRefresher {
  FakeSessionRefresher({this.outcome = RefreshOutcome.sessionEnded});

  RefreshOutcome outcome;
  int calls = 0;

  @override
  Future<RefreshOutcome> refresh() async {
    calls++;
    return outcome;
  }
}

/// In-memory [DeviceIdStore] with a fixed ID.
class FakeDeviceIdStore implements DeviceIdStore {
  FakeDeviceIdStore([this.id = 'device-1']);

  final String id;
  int calls = 0;

  @override
  Future<String> getOrCreate() async {
    calls++;
    return id;
  }
}

/// [Ticker] driven by the test: call [tick] to advance one second.
class FakeTicker implements Ticker {
  final _controller = StreamController<void>.broadcast(sync: true);

  bool get hasListener => _controller.hasListener;

  void tick([int times = 1]) {
    for (var i = 0; i < times; i++) {
      _controller.add(null);
    }
  }

  @override
  Stream<void> seconds() => _controller.stream;
}
