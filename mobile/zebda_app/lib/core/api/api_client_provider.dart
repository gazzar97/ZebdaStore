import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../network/dio_provider.dart';
import 'generated/zebda_api_client.dart';

part 'api_client_provider.g.dart';

/// Generated API client (swagger_parser) over the app's configured [Dio].
@Riverpod(keepAlive: true)
ZebdaApiClient apiClient(Ref ref) => ZebdaApiClient(ref.watch(dioProvider));
