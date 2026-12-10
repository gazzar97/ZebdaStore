import 'package:dio/dio.dart';

import '../storage/token_store.dart';

/// `RequestOptions.extra` key: set to `true` to send a request without a token.
const anonymousExtraKey = 'anonymous';

/// Stub for P1.7: attaches the stored access token; no refresh yet.
class AuthInterceptor extends Interceptor {
  AuthInterceptor(this._tokenStore);

  final TokenStore _tokenStore;

  @override
  Future<void> onRequest(
    RequestOptions options,
    RequestInterceptorHandler handler,
  ) async {
    if (options.extra[anonymousExtraKey] != true) {
      final String? token;
      try {
        token = await _tokenStore.readAccessToken();
      } on Object catch (e, st) {
        handler.reject(
          DioException(requestOptions: options, error: e, stackTrace: st),
          true,
        );
        return;
      }
      if (token != null && token.isNotEmpty) {
        options.headers['Authorization'] = 'Bearer $token';
      }
    }
    handler.next(options);
  }

  @override
  void onError(DioException err, ErrorInterceptorHandler handler) {
    // TODO(P1.7): refresh rotation on 401 (single-flight refresh + retry).
    handler.next(err);
  }
}
