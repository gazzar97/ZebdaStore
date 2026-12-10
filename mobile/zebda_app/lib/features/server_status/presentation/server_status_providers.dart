import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/api/api_client_provider.dart';
import '../data/api_server_status_repository.dart';
import '../domain/server_status.dart';

part 'server_status_providers.g.dart';

@riverpod
ServerStatusRepository serverStatusRepository(Ref ref) =>
    ApiServerStatusRepository(ref.watch(apiClientProvider));

/// No automatic retry: the screen offers an explicit retry button.
Duration? _noRetry(int retryCount, Object error) => null;

@Riverpod(retry: _noRetry)
Future<ServerStatus> serverStatus(Ref ref) =>
    ref.watch(serverStatusRepositoryProvider).check();
