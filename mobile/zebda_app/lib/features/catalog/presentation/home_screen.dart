import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/ui/feedback.dart';
import '../../../core/ui/skeleton.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../../notifications/presentation/widgets/notifications_bell.dart';
import '../domain/catalog.dart';
import 'home_controller.dart';
import 'widgets/category_avatar.dart';
import 'widgets/product_card_view.dart';

/// M05 home (P2 scope, 07): brand app bar with a search field, top-level
/// categories, "on sale" and "newest" strips. Empty sections are hidden.
/// Customers also get the notifications bell (P4).
class HomeScreen extends ConsumerWidget {
  const HomeScreen({super.key});

  Future<void> _refresh(BuildContext context, WidgetRef ref) async {
    try {
      await ref.read(homeControllerProvider.notifier).refresh();
    } on Object catch (error) {
      if (context.mounted) {
        showSnack(context, failureMessage(AppLocalizations.of(context), error));
      }
    }
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final home = ref.watch(homeControllerProvider);
    final value = home.value;

    final Widget body;
    if (value != null) {
      body = RefreshIndicator(
        key: const Key('home-refresh'),
        onRefresh: () => _refresh(context, ref),
        child: value.isEmpty
            ? _EmptyHome(message: l10n.homeEmpty)
            : _HomeContent(content: value),
      );
    } else if (home.hasError && !home.isLoading) {
      body = ErrorRetryView(
        error: home.error,
        onRetry: () => ref.invalidate(homeControllerProvider),
      );
    } else {
      body = const _HomeSkeleton();
    }

    return Scaffold(
      appBar: AppBar(
        title: Row(
          mainAxisSize: MainAxisSize.min,
          spacing: AppSpacing.space3,
          children: [
            // Decorative: the brand name beside it carries the semantics.
            Image.asset(
              'assets/images/logo.png',
              key: const Key('home-logo'),
              width: AppSizes.brandLogo,
              height: AppSizes.brandLogo,
              excludeFromSemantics: true,
            ),
            Flexible(
              child: Text(
                l10n.appTitle,
                key: const Key('home-brand'),
                overflow: TextOverflow.ellipsis,
                style: theme.textTheme.titleLarge?.copyWith(
                  color: theme.colorScheme.primary,
                ),
              ),
            ),
          ],
        ),
        actions: const [NotificationsBell()],
        bottom: const PreferredSize(
          preferredSize: Size.fromHeight(
            AppSizes.minTouchTarget + AppSpacing.space4,
          ),
          child: _SearchEntry(),
        ),
      ),
      body: SafeArea(child: body),
    );
  }
}

/// Read-only search field: opens M07.
class _SearchEntry extends StatelessWidget {
  const _SearchEntry();

  void _open(BuildContext context) => context.push(AppRoutes.search);

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final colors = theme.colorScheme;
    return Padding(
      padding: const EdgeInsetsDirectional.fromSTEB(
        AppSpacing.space4,
        0,
        AppSpacing.space4,
        AppSpacing.space4,
      ),
      child: Semantics(
        button: true,
        label: l10n.searchHint,
        excludeSemantics: true,
        onTap: () => _open(context),
        // M3 SearchBar: stadium shape and surfaceContainerHigh by default.
        child: SearchBar(
          key: const Key('home-search'),
          readOnly: true,
          onTap: () => _open(context),
          hintText: l10n.searchHint,
          leading: Icon(
            Icons.search,
            size: AppSizes.icon,
            color: colors.onSurfaceVariant,
          ),
          elevation: const WidgetStatePropertyAll(AppElevation.level0),
          constraints: const BoxConstraints(minHeight: AppSizes.minTouchTarget),
        ),
      ),
    );
  }
}

class _HomeContent extends StatelessWidget {
  const _HomeContent({required this.content});

  final HomeContent content;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return ListView(
      key: const Key('home-list'),
      padding: const EdgeInsets.symmetric(vertical: AppSpacing.space4),
      children: [
        if (content.categories.isNotEmpty)
          _HorizontalStrip(
            key: const Key('home-categories'),
            children: [
              for (final category in content.categories)
                SizedBox(
                  width: CategoryAvatar.stripWidth,
                  child: CategoryAvatar(
                    category: category,
                    onTap: () =>
                        context.go(AppRoutes.categoryPath(category.id)),
                  ),
                ),
            ],
          ),
        if (content.onSale.isNotEmpty)
          _ProductSection(
            key: const Key('home-on-sale'),
            title: l10n.homeOnSale,
            seeAllKey: const Key('home-on-sale-all'),
            seeAllPath: AppRoutes.productsPath(onSale: true),
            products: content.onSale,
          ),
        if (content.newest.isNotEmpty)
          _ProductSection(
            key: const Key('home-newest'),
            title: l10n.homeNewest,
            seeAllKey: const Key('home-newest-all'),
            seeAllPath: AppRoutes.productsPath(sort: ProductSort.newest),
            products: content.newest,
          ),
      ],
    );
  }
}

class _ProductSection extends StatelessWidget {
  const _ProductSection({
    required this.title,
    required this.seeAllKey,
    required this.seeAllPath,
    required this.products,
    super.key,
  });

  final String title;
  final Key seeAllKey;
  final String seeAllPath;
  final List<ProductCard> products;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Padding(
      padding: const EdgeInsets.only(top: AppSpacing.space4),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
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
                      title,
                      style: Theme.of(context).textTheme.titleMedium,
                    ),
                  ),
                ),
                TextButton(
                  key: seeAllKey,
                  style: TextButton.styleFrom(
                    minimumSize: const Size(
                      AppSizes.minTouchTarget,
                      AppSizes.minTouchTarget,
                    ),
                  ),
                  onPressed: () => context.push(seeAllPath),
                  child: Semantics(
                    label: l10n.seeAllSemantics(title),
                    excludeSemantics: true,
                    child: Text(l10n.seeAll),
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(height: AppSpacing.space2),
          _HorizontalStrip(
            children: [
              for (final product in products)
                SizedBox(
                  width: AppSizes.productCardWidth,
                  child: ProductCardView(
                    product: product,
                    onTap: () =>
                        context.push(AppRoutes.productPath(product.id)),
                  ),
                ),
            ],
          ),
        ],
      ),
    );
  }
}

/// Horizontally scrolling row whose height follows its tallest child (no
/// fixed height, so it grows with the text scale).
class _HorizontalStrip extends StatelessWidget {
  const _HorizontalStrip({required this.children, super.key});

  final List<Widget> children;

  @override
  Widget build(BuildContext context) => SingleChildScrollView(
    scrollDirection: Axis.horizontal,
    padding: const EdgeInsetsDirectional.symmetric(
      horizontal: AppSpacing.space4,
    ),
    child: IntrinsicHeight(
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        spacing: AppSpacing.space3,
        children: children,
      ),
    ),
  );
}

class _EmptyHome extends StatelessWidget {
  const _EmptyHome({required this.message});

  final String message;

  @override
  Widget build(BuildContext context) => LayoutBuilder(
    // Scrollable so pull-to-refresh also works on the empty state.
    builder: (context, constraints) => SingleChildScrollView(
      physics: const AlwaysScrollableScrollPhysics(),
      child: ConstrainedBox(
        constraints: BoxConstraints(minHeight: constraints.maxHeight),
        child: Center(
          child: Padding(
            padding: const EdgeInsets.all(AppSpacing.space6),
            child: Text(
              message,
              key: const Key('home-empty'),
              style: Theme.of(context).textTheme.titleMedium,
              textAlign: TextAlign.center,
            ),
          ),
        ),
      ),
    ),
  );
}

class _HomeSkeleton extends StatelessWidget {
  const _HomeSkeleton();

  @override
  Widget build(BuildContext context) => SkeletonScope(
    key: const Key('home-loading'),
    child: ListView(
      physics: const NeverScrollableScrollPhysics(),
      padding: const EdgeInsets.all(AppSpacing.space4),
      children: [
        Row(
          spacing: AppSpacing.space4,
          children: [
            for (var i = 0; i < 3; i++)
              const SkeletonBox(
                width: AppSizes.categoryAvatar,
                height: AppSizes.categoryAvatar,
                radius: AppRadius.full,
              ),
          ],
        ),
        const SizedBox(height: AppSpacing.space6),
        const SkeletonBox(
          width: AppSizes.buttonMinWidth,
          height: AppSpacing.space6,
        ),
        const SizedBox(height: AppSpacing.space3),
        Row(
          spacing: AppSpacing.space3,
          children: [
            for (var i = 0; i < 2; i++)
              const Expanded(
                child: AspectRatio(aspectRatio: 1, child: SkeletonBox()),
              ),
          ],
        ),
      ],
    ),
  );
}
