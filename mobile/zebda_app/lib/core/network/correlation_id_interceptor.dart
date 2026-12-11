import 'package:dio/dio.dart';
import 'package:uuid/uuid.dart';

/// Header carrying the request correlation ID (06 §1, NFR-14).
const correlationIdHeader = 'X-Correlation-Id';

/// `RequestOptions.extra` key holding the request's correlation ID.
const correlationIdExtraKey = 'correlationId';

/// Adds a UUID v4 `X-Correlation-Id` to every request unless the caller
/// already set one, and records it in `options.extra['correlationId']`.
class CorrelationIdInterceptor extends Interceptor {
  CorrelationIdInterceptor({String Function()? idGenerator})
    : _idGenerator = idGenerator ?? const Uuid().v4;

  final String Function() _idGenerator;

  @override
  void onRequest(RequestOptions options, RequestInterceptorHandler handler) {
    final existing = _existingId(options.headers);
    final id = existing ?? _idGenerator();
    if (existing == null) {
      options.headers[correlationIdHeader] = id;
    }
    options.extra[correlationIdExtraKey] = id;
    handler.next(options);
  }

  static String? _existingId(Map<String, dynamic> headers) {
    for (final entry in headers.entries) {
      if (entry.key.toLowerCase() == correlationIdHeader.toLowerCase()) {
        final value = entry.value;
        if (value is String && value.isNotEmpty) {
          return value;
        }
      }
    }
    return null;
  }
}
