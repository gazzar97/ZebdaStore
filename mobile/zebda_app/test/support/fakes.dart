import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:zebda_app/core/storage/token_store.dart';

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

typedef FakeHandler = ResponseBody Function(RequestOptions options);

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
    return handler(options);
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
