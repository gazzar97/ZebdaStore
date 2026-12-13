import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/back_to_home.dart';
import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/catalog.dart';
import 'catalog_providers.dart';
import 'product_search_controller.dart';
import 'widgets/product_results.dart';

/// M07 search: autofocused field in the app bar; below 2 characters the
/// recent searches (tap → search, per-item remove, clear all); otherwise
/// the results (sort `Relevance`, paged like M06). A query is saved when
/// submitted or when one of its results is opened.
class SearchScreen extends ConsumerStatefulWidget {
  const SearchScreen({super.key});

  @override
  ConsumerState<SearchScreen> createState() => _SearchScreenState();
}

class _SearchScreenState extends ConsumerState<SearchScreen> {
  final _field = TextEditingController();

  ProductSearchController get _search =>
      ref.read(productSearchControllerProvider.notifier);

  SearchHistoryController get _history =>
      ref.read(searchHistoryControllerProvider.notifier);

  @override
  void dispose() {
    _field.dispose();
    super.dispose();
  }

  void _submit(String text) {
    final saved = _search.submit(text);
    if (saved != null) {
      _history.add(saved);
    }
  }

  void _useRecent(String query) {
    _field.value = TextEditingValue(
      text: query,
      selection: TextSelection.collapsed(offset: query.length),
    );
    _submit(query);
    FocusManager.instance.primaryFocus?.unfocus();
  }

  void _clear() {
    _field.clear();
    _search.textChanged('');
  }

  void _open(ProductCard product, ProductQuery query) {
    final text = query.q;
    if (text != null) {
      _history.add(text);
    }
    context.push(AppRoutes.productPath(product.id));
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final state = ref.watch(productSearchControllerProvider);
    final query = state.query;

    return BackToHomeScope(
      child: Scaffold(
        appBar: AppBar(
          leading: const BackToHomeButton(),
          titleSpacing: 0,
          title: TextField(
            key: const Key('search-field'),
            controller: _field,
            autofocus: true,
            textInputAction: TextInputAction.search,
            onChanged: _search.textChanged,
            onSubmitted: _submit,
            decoration: InputDecoration(
              hintText: l10n.searchHint,
              border: InputBorder.none,
            ),
          ),
          actions: [
            if (state.text.isNotEmpty)
              IconButton(
                key: const Key('search-clear'),
                tooltip: l10n.clearSearch,
                icon: const Icon(Icons.close),
                onPressed: _clear,
              ),
          ],
        ),
        body: SafeArea(
          child: query == null
              ? _RecentSearches(onUse: _useRecent)
              : ProductResults(
                  key: const Key('search-results'),
                  query: query,
                  empty: l10n.searchNoResults(query.q ?? ''),
                  onOpen: (product) => _open(product, query),
                ),
        ),
      ),
    );
  }
}

class _RecentSearches extends ConsumerWidget {
  const _RecentSearches({required this.onUse});

  final ValueChanged<String> onUse;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final history = ref.watch(searchHistoryControllerProvider).value ?? [];
    final controller = ref.read(searchHistoryControllerProvider.notifier);

    if (history.isEmpty) {
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(AppSpacing.space6),
          child: Text(
            l10n.searchMinLength,
            key: const Key('search-hint'),
            style: theme.textTheme.bodyLarge?.copyWith(
              color: theme.colorScheme.onSurfaceVariant,
            ),
            textAlign: TextAlign.center,
          ),
        ),
      );
    }
    return ListView(
      key: const Key('search-history'),
      padding: const EdgeInsets.symmetric(vertical: AppSpacing.space2),
      children: [
        Padding(
          padding: const EdgeInsetsDirectional.fromSTEB(
            AppSpacing.space4,
            0,
            AppSpacing.space2,
            0,
          ),
          child: Row(
            children: [
              Expanded(
                child: Semantics(
                  header: true,
                  child: Text(
                    l10n.recentSearches,
                    style: theme.textTheme.titleSmall,
                  ),
                ),
              ),
              TextButton(
                key: const Key('search-history-clear'),
                style: TextButton.styleFrom(
                  minimumSize: const Size(
                    AppSizes.minTouchTarget,
                    AppSizes.minTouchTarget,
                  ),
                ),
                onPressed: controller.clear,
                child: Text(l10n.clearAll),
              ),
            ],
          ),
        ),
        for (final query in history)
          ListTile(
            key: Key('search-history-$query'),
            minTileHeight: AppSizes.listItemHeight,
            leading: const Icon(Icons.history),
            title: Text(query, maxLines: 1, overflow: TextOverflow.ellipsis),
            onTap: () => onUse(query),
            trailing: IconButton(
              key: Key('search-history-remove-$query'),
              tooltip: l10n.removeRecentSearch(query),
              icon: const Icon(Icons.close),
              onPressed: () => controller.remove(query),
            ),
          ),
      ],
    );
  }
}
