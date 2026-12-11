import 'package:dio/dio.dart';

import '../storage/token_store.dart';
import 'session_refresher.dart';

/// `RequestOptions.extra` key: set to `true` to send a request without a
/// token (OTP request/verify and refresh). Such requests are never refreshed.
const anonymousExtraKey = 'anonymous';

/// `RequestOptions.extra` key set on the single retry after a refresh, so a
/// second 401 is passed on instead of refreshing again.
const authRetriedExtraKey = 'authRetried';

/// `RequestOptions.extra` key holding the [RefreshOutcome] when a 401 could
/// not be fixed by refreshing (read by `ProblemDetailsInterceptor`).
const authRefreshOutcomeExtraKey = 'authRefreshOutcome';

const _authorizationHeader = 'Authorization';
const _bearerPrefix = 'Bearer ';

/// Attaches the stored access token and, on a 401 to an authenticated
/// request, rotates the session once ([SessionRefresher], single-flight)
/// and retries the original request with the new token.
///
/// Never logs tokens.
class AuthInterceptor extends Interceptor {
  AuthInterceptor({
    required this._tokenStore,
    required this._refresher,
    required this._retry,
  });

  final TokenStore _tokenStore;
  final SessionRefresher _refresher;
  final Future<Response<dynamic>> Function(RequestOptions options) _retry;

  @override
  Future<void> onRequest(
    RequestOptions options,
    RequestInterceptorHandler handler,
  ) async {
    _removeAuthorization(options.headers);
    if (options.extra[anonymousExtraKey] != true) {
      final token = await _readAccessToken();
      if (token != null && token.isNotEmpty) {
        options.headers[_authorizationHeader] = '$_bearerPrefix$token';
      }
    }
    handler.next(options);
  }

  @override
  Future<void> onError(
    DioException err,
    ErrorInterceptorHandler handler,
  ) async {
    final request = err.requestOptions;
    final sentToken = _bearerToken(request.headers);
    if (err.response?.statusCode != 401 ||
        request.extra[anonymousExtraKey] == true ||
        request.extra[authRetriedExtraKey] == true ||
        sentToken == null) {
      handler.next(err);
      return;
    }

    // Another caller may already have rotated while this request was in
    // flight: then just retry with the newer token instead of rotating again.
    final current = await _readAccessToken();
    final RefreshOutcome outcome;
    if (current != null && current.isNotEmpty && current != sentToken) {
      outcome = RefreshOutcome.refreshed;
    } else {
      outcome = await _refresher.refresh();
    }
    if (outcome != RefreshOutcome.refreshed) {
      // Lets callers tell "refresh failed for now" from "session over".
      request.extra[authRefreshOutcomeExtraKey] = outcome;
      handler.next(err);
      return;
    }

    final retryOptions = request.copyWith(
      extra: {...request.extra, authRetriedExtraKey: true},
    );
    try {
      handler.resolve(await _retry(retryOptions));
    } on DioException catch (retryError) {
      handler.next(retryError);
    }
  }

  /// A storage failure sends the request without a token (the API answers
  /// 401); nothing about the failure is logged.
  Future<String?> _readAccessToken() async {
    try {
      return await _tokenStore.readAccessToken();
    } on Object {
      return null;
    }
  }

  static void _removeAuthorization(Map<String, dynamic> headers) =>
      headers.removeWhere(
        (key, _) => key.toLowerCase() == _authorizationHeader.toLowerCase(),
      );

  static String? _bearerToken(Map<String, dynamic> headers) {
    for (final entry in headers.entries) {
      final value = entry.value;
      if (entry.key.toLowerCase() == _authorizationHeader.toLowerCase() &&
          value is String &&
          value.startsWith(_bearerPrefix)) {
        return value.substring(_bearerPrefix.length);
      }
    }
    return null;
  }
}
