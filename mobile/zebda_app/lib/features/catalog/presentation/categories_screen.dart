import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/feedback.dart';
import '../../../core/ui/skeleton.dart';
import '../../../l10n/gen/app_localizations.dart';
import 'catalog_providers.dart';
import 'widgets/category_avatar.dart';
import 'widgets/product_grid.dart';

/// M08a categories tab: grid of the top-level categories (`GET /categories`,
/// depth 1) → M06 for the tapped category.
class CategoriesScreen extends ConsumerWidget {
  const CategoriesScreen({super.key});

  static const _columns = 3;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final categories = ref.watch(categoriesProvider);
    final value = categories.value;

    final Widget body;
    if (categories.hasError && !categories.isLoading) {
      body = ErrorRetryView(
        error: categories.error,
        onRetry: () => ref.invalidate(categoriesProvider),
      );
    } else if (value == null) {
      body = SkeletonScope(
        key: const Key('categories-loading'),
        child: CustomScrollView(
          physics: const NeverScrollableScrollPhysics(),
          slivers: [
            SliverPadding(
              padding: const EdgeInsets.all(AppSpacing.space4),
              sliver: SliverRowGrid(
                columns: _columns,
                itemCount: _columns * 2,
                itemBuilder: (_, _) => const Center(
                  child: SkeletonBox(
                    width: AppSizes.categoryAvatar,
                    height: AppSizes.categoryAvatar,
                    radius: AppRadius.full,
                  ),
                ),
              ),
            ),
          ],
        ),
      );
    } else {
      final topLevel = value.where((c) => c.depth == 1).toList();
      body = topLevel.isEmpty
          ? Center(
              child: Padding(
                padding: const EdgeInsets.all(AppSpacing.space6),
                child: Text(
                  l10n.categoriesEmpty,
                  key: const Key('categories-empty'),
                  style: Theme.of(context).textTheme.titleMedium,
                  textAlign: TextAlign.center,
                ),
              ),
            )
          : RefreshIndicator(
              onRefresh: () async {
                try {
                  ref.invalidate(categoriesProvider);
                  await ref.read(categoriesProvider.future);
                } on Object {
                  // The error state (with retry) replaces the grid.
                }
              },
              child: CustomScrollView(
                key: const Key('categories-grid'),
                physics: const AlwaysScrollableScrollPhysics(),
                slivers: [
                  SliverPadding(
                    padding: const EdgeInsets.all(AppSpacing.space4),
                    sliver: SliverRowGrid(
                      columns: _columns,
                      spacing: AppSpacing.space4,
                      itemCount: topLevel.length,
                      itemBuilder: (context, index) => CategoryAvatar(
                        category: topLevel[index],
                        onTap: () => context.go(
                          AppRoutes.categoryPath(topLevel[index].id),
                        ),
                      ),
                    ),
                  ),
                ],
              ),
            );
    }

    return Scaffold(
      appBar: AppBar(title: Text(l10n.navCategories)),
      body: SafeArea(child: body),
    );
  }
}
