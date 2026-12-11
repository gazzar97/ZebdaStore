import 'dart:convert';

import 'package:dio/dio.dart';

import 'api_failure.dart';
import 'auth_interceptor.dart';
import 'correlation_id_interceptor.dart';
import 'session_refresher.dart';

/// Converts every [DioException] into one whose `error` is an [ApiFailure]
/// (RFC 9457 Problem Details -> [ApiProblem], see 06 §1.1).
///
/// The client keeps no list of codes: any `code` is mapped as-is.
class ProblemDetailsInterceptor extends Interceptor {
  const ProblemDetailsInterceptor();

  @override
  void onError(DioException err, ErrorInterceptorHandler handler) {
    handler.next(err.copyWith(error: mapToFailure(err)));
  }

  /// Maps [err] to an [ApiFailure]. Never throws.
  static ApiFailure mapToFailure(DioException err) {
    final existing = err.error;
    if (existing is ApiFailure) {
      return existing;
    }
    final correlationId = _correlationId(err);
    try {
      switch (err.type) {
        case DioExceptionType.connectionTimeout:
        case DioExceptionType.sendTimeout:
        case DioExceptionType.receiveTimeout:
        case DioExceptionType.connectionError:
          return NetworkFailure(correlationId: correlationId);
        case DioExceptionType.badResponse:
          return _fromResponse(
            err.response,
            correlationId,
            err.response?.statusCode == 401
                ? _sessionRefresh(err.requestOptions.extra)
                : null,
          );
        case DioExceptionType.cancel:
        case DioExceptionType.badCertificate:
        case DioExceptionType.transformTimeout:
        case DioExceptionType.unknown:
          return UnexpectedFailure(
            status: err.response?.statusCode,
            correlationId: correlationId,
          );
      }
    } on Object {
      return UnexpectedFailure(
        status: err.response?.statusCode,
        correlationId: correlationId,
      );
    }
  }

  static ApiFailure _fromResponse(
    Response<dynamic>? response,
    String? correlationId,
    RefreshOutcome? sessionRefresh,
  ) {
    final httpStatus = response?.statusCode;
    final body = _decodeBody(response?.data);
    if (body == null) {
      return UnexpectedFailure(
        status: httpStatus,
        correlationId: correlationId,
      );
    }

    final code = body['code'];
    final title = body['title'];
    // Problem detection: `application/problem+json` or any JSON object with
    // string `code` and `title`. Either way an ApiProblem needs both fields
    // (title is shown, code drives logic); a problem+json body without them
    // is treated as unexpected rather than inventing a code or title.
    if (code is! String || title is! String) {
      return UnexpectedFailure(
        status: httpStatus,
        correlationId: correlationId,
      );
    }

    final bodyStatus = body['status'];
    final detail = body['detail'];
    final traceId = body['traceId'];
    return ApiProblem(
      status: bodyStatus is int ? bodyStatus : (httpStatus ?? 0),
      code: code,
      title: title,
      detail: detail is String ? detail : null,
      traceId: traceId is String ? traceId : null,
      errors: _parseErrors(body['errors']),
      sessionRefresh: sessionRefresh,
      correlationId: correlationId,
    );
  }

  static Map<String, dynamic>? _decodeBody(Object? data) {
    Object? decoded = data;
    if (data is String) {
      try {
        decoded = jsonDecode(data);
      } on FormatException {
        return null;
      }
    }
    if (decoded is Map<String, dynamic>) {
      return decoded;
    }
    return null;
  }

  /// Defensive: malformed entries are skipped, a malformed map yields `{}`.
  static Map<String, List<String>> _parseErrors(Object? raw) {
    if (raw is! Map) {
      return const {};
    }
    final result = <String, List<String>>{};
    for (final entry in raw.entries) {
      final key = entry.key;
      final value = entry.value;
      if (key is! String || value is! List) {
        continue;
      }
      result[key] = List.unmodifiable(value.whereType<String>());
    }
    return Map.unmodifiable(result);
  }

  /// What the auth interceptor did about a 401 on this request, if anything.
  static RefreshOutcome? _sessionRefresh(Map<String, dynamic> extra) {
    if (extra[authRetriedExtraKey] == true) {
      return RefreshOutcome.refreshed;
    }
    final outcome = extra[authRefreshOutcomeExtraKey];
    return outcome is RefreshOutcome ? outcome : null;
  }

  static String? _correlationId(DioException err) {
    final fromHeader = err.response?.headers.value(correlationIdHeader);
    if (fromHeader != null && fromHeader.isNotEmpty) {
      return fromHeader;
    }
    final fromExtra = err.requestOptions.extra[correlationIdExtraKey];
    return fromExtra is String ? fromExtra : null;
  }
}
