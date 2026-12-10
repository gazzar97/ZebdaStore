import 'package:dio/dio.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../config/app_config.dart';
import '../storage/token_store.dart';
import 'auth_interceptor.dart';
import 'correlation_id_interceptor.dart';
import 'problem_details_interceptor.dart';

part 'dio_provider.g.dart';

/// Builds the app's [Dio]. Interceptor order matters: correlation ID ->
/// auth -> Problem Details (last, so it sees every error).
Dio createDio(Uri baseUrl, TokenStore tokenStore) {
  final dio = Dio(
    BaseOptions(
      baseUrl: baseUrl.toString(),
      connectTimeout: const Duration(seconds: 10),
      receiveTimeout: const Duration(seconds: 15),
      headers: {'Accept': 'application/json'},
    ),
  );
  dio.interceptors.addAll([
    CorrelationIdInterceptor(),
    AuthInterceptor(tokenStore),
    const ProblemDetailsInterceptor(),
  ]);
  return dio;
}

@Riverpod(keepAlive: true)
Dio dio(Ref ref) => createDio(
  ref.watch(appConfigProvider).apiBaseUrl,
  ref.watch(tokenStoreProvider),
);
