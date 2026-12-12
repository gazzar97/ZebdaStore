import 'dart:async';

import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/api/api_client_provider.dart';
import '../../auth/domain/auth_state.dart';
import '../../auth/presentation/auth_controller.dart';
import '../data/api_catalog_repository.dart';
import '../data/prefs_search_history.dart';
import '../domain/catalog.dart';

part 'catalog_providers.g.dart';

/// No automatic retry: screens offer an explicit retry button.
Duration? noRetry(int retryCount, Object error) => null;

@Riverpod(keepAlive: true)
CatalogRepository catalogRepository(Ref ref) =>
    ApiCatalogRepository(ref.watch(apiClientProvider));

@Riverpod(keepAlive: true)
SearchHistory searchHistory(Ref ref) => PrefsSearchHistory();

/// `GET /categories`, cached for the session (categories tab, listing
/// titles and sub-category chips). Retry = `ref.invalidate`.
@Riverpod(keepAlive: true, retry: noRetry)
Future<List<Category>> categories(Ref ref) =>
    ref.watch(catalogRepositoryProvider).listCategories();

/// Recent searches on the device (M07), newest first.
@Riverpod(keepAlive: true, retry: noRetry)
class SearchHistoryController extends _$SearchHistoryController {
  @override
  Future<List<String>> build() => ref.watch(searchHistoryProvider).load();

  Future<void> add(String query) =>
      _update(() => ref.read(searchHistoryProvider).add(query));

  Future<void> remove(String query) =>
      _update(() => ref.read(searchHistoryProvider).remove(query));

  Future<void> clear() => _update(() async {
    await ref.read(searchHistoryProvider).clear();
    return const <String>[];
  });

  /// Best effort: a failing store (e.g. SharedPreferences) keeps the
  /// current list and never surfaces an error to the search screen.
  Future<void> _update(Future<List<String>> Function() change) async {
    final List<String> next;
    try {
      next = await change();
    } on Object {
      return;
    }
    if (ref.mounted) {
      state = AsyncData(next);
    }
  }
}

/// Clears the recent searches whenever the session ends (logout, account
/// deletion, revoked session, or no session at start-up). Watched by the
/// app root so it lives as long as the app; `auth` never imports `catalog`.
@Riverpod(keepAlive: true)
void searchHistorySessionGuard(Ref ref) {
  ref.listen<AuthState>(authControllerProvider, (previous, next) {
    if (next is Unauthenticated && previous is! Unauthenticated) {
      unawaited(_clearHistory(ref));
    }
  });
}

Future<void> _clearHistory(Ref ref) async {
  try {
    await ref.read(searchHistoryProvider).clear();
  } on Object {
    // Best effort: an unreadable preferences store holds no history either.
  }
  if (ref.mounted) {
    ref.invalidate(searchHistoryControllerProvider);
  }
}
