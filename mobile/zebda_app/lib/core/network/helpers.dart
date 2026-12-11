import 'package:dio/dio.dart';

import 'api_failure.dart';
import 'problem_details_interceptor.dart';

/// Runs an API [call] so callers only ever see [ApiFailure]s.
///
/// Repositories wrap every generated-client call with it; presentation then
/// shows `ApiProblem.title` or a generic localised message.
Future<T> guardApi<T>(Future<T> Function() call) async {
  try {
    return await call();
  } on DioException catch (e) {
    final error = e.error;
    if (error is ApiFailure) {
      throw error;
    }
    throw ProblemDetailsInterceptor.mapToFailure(e);
  } on ApiFailure {
    rethrow;
  } on Object {
    // Includes DTO parsing errors (e.g. a malformed 200 body).
    throw const UnexpectedFailure();
  }
}
