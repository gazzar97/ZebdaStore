import 'package:dio/dio.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../config/app_config.dart';
import '../storage/token_store.dart';
import 'auth_interceptor.dart';
import 'correlation_id_interceptor.dart';
import 'problem_details_interceptor.dart';
import 'session_refresher.dart';

part 'dio_provider.g.dart';

Dio _baseDio(Uri baseUrl) => Dio(
  BaseOptions(
    baseUrl: baseUrl.toString(),
    connectTimeout: const Duration(seconds: 10),
    receiveTimeout: const Duration(seconds: 15),
    headers: {'Accept': 'application/json'},
  ),
);

/// Builds the app's [Dio]. Interceptor order matters: correlation ID ->
/// auth (token + refresh/retry on 401) -> Problem Details (last, so it sees
/// every error). [sessionEndReporter] learns about `403 customer.blocked`
/// and a `401` after a successful refresh on signed-in requests.
Dio createDio(
  Uri baseUrl,
  TokenStore tokenStore, {
  required SessionRefresher refresher,
  SessionEndReporter? sessionEndReporter,
}) {
  final dio = _baseDio(baseUrl);
  dio.interceptors.addAll([
    CorrelationIdInterceptor(),
    AuthInterceptor(
      tokenStore: tokenStore,
      refresher: refresher,
      retry: dio.fetch,
    ),
    ProblemDetailsInterceptor(sessionEndReporter: sessionEndReporter),
  ]);
  return dio;
}

/// [Dio] for the refresh call itself: correlation ID + Problem Details only,
/// never the [AuthInterceptor] (a 401 here must not trigger another refresh)
/// and no session-end reporting (the refresher reports its own outcome).
Dio createAuthDio(Uri baseUrl) {
  final dio = _baseDio(baseUrl);
  dio.interceptors.addAll([
    CorrelationIdInterceptor(),
    const ProblemDetailsInterceptor(),
  ]);
  return dio;
}

@Riverpod(keepAlive: true)
Dio authDio(Ref ref) => createAuthDio(ref.watch(appConfigProvider).apiBaseUrl);

@Riverpod(keepAlive: true)
Dio dio(Ref ref) => createDio(
  ref.watch(appConfigProvider).apiBaseUrl,
  ref.watch(tokenStoreProvider),
  refresher: ref.watch(sessionRefresherProvider),
  sessionEndReporter: ref.watch(sessionEndReporterProvider),
);
