import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/state/no_retry.dart';
import '../domain/catalog.dart';
import 'catalog_providers.dart';

part 'home_controller.g.dart';

/// `GET /home` for M05. Kept alive so switching tabs keeps the content.
@Riverpod(keepAlive: true, retry: noRetry)
class HomeController extends _$HomeController {
  @override
  Future<HomeContent> build() => ref.watch(catalogRepositoryProvider).getHome();

  /// Pull-to-refresh: reloads while the current content stays visible.
  /// Throws `ApiFailure` when the reload fails (the caller shows it).
  Future<void> refresh() async {
    ref.invalidateSelf();
    await future;
  }
}
