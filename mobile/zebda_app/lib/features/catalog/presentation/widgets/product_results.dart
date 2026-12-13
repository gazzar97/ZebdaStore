import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';

import '../../../../app/theme/app_tokens.dart';
import '../../../../core/ui/feedback.dart';
import '../../../../core/ui/skeleton.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../domain/catalog.dart';
import '../product_listing_controller.dart';
import 'product_grid.dart';

/// Paged product grid for one [query] (M06 and M07): skeleton, error with
/// retry, [empty] state, 2-column grid with infinite scroll (the next page
/// loads when less than one screen of content is left) and a footer with
/// progress or a retry for a failed page. [header] slivers (chips) stay on
/// top in every state.
class ProductResults extends ConsumerWidget {
  const ProductResults({
    required this.query,
    required this.empty,
    required this.onOpen,
    this.header = const [],
    super.key,
  });

  final ProductQuery query;
  final String empty;
  final ValueChanged<ProductCard> onOpen;
  final List<Widget> header;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final provider = productListingControllerProvider(query);
    final listing = ref.watch(provider);
    final value = listing.value;
    final controller = ref.read(provider.notifier);

    final List<Widget> content;
    if (listing.hasError && !listing.isLoading) {
      content = [
        SliverFillRemaining(
          hasScrollBody: false,
          child: ErrorRetryView(
            error: listing.error,
            onRetry: () => ref.invalidate(provider),
          ),
        ),
      ];
    } else if (value == null || (listing.isLoading && !listing.isRefreshing)) {
      content = const [_GridSkeleton()];
    } else if (value.items.isEmpty) {
      content = [
        SliverFillRemaining(
          hasScrollBody: false,
          child: Center(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.space6),
              child: Text(
                empty,
                key: const Key('products-empty'),
                style: Theme.of(context).textTheme.titleMedium,
                textAlign: TextAlign.center,
              ),
            ),
          ),
        ),
      ];
    } else {
      content = [
        SliverPadding(
          padding: const EdgeInsets.all(AppSpacing.space4),
          sliver: ProductGrid(products: value.items, onOpen: onOpen),
        ),
        SliverToBoxAdapter(
          child: _Footer(
            state: value,
            onRetry: () => controller.retryLoadMore(),
          ),
        ),
      ];
    }

    return NotificationListener<ScrollNotification>(
      onNotification: (notification) {
        final metrics = notification.metrics;
        if (metrics.axis == Axis.vertical &&
            metrics.extentAfter < metrics.viewportDimension &&
            (value?.hasMore ?? false)) {
          controller.loadMore();
        }
        return false;
      },
      child: RefreshIndicator(
        onRefresh: () async {
          try {
            await controller.refresh();
          } on Object {
            // The error state (with retry) replaces the grid.
          }
        },
        child: CustomScrollView(
          key: const Key('products-scroll'),
          physics: const AlwaysScrollableScrollPhysics(),
          slivers: [...header, ...content],
        ),
      ),
    );
  }
}

class _Footer extends StatelessWidget {
  const _Footer({required this.state, required this.onRetry});

  final PagedProducts state;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    if (state.loadMoreError != null) {
      return Padding(
        key: const Key('products-load-more-error'),
        padding: const EdgeInsets.all(AppSpacing.space4),
        child: Column(
          children: [
            Text(
              l10n.loadMoreFailed,
              style: Theme.of(context).textTheme.bodyMedium,
              textAlign: TextAlign.center,
            ),
            const SizedBox(height: AppSpacing.space2),
            OutlinedButton(
              key: const Key('products-load-more-retry'),
              style: OutlinedButton.styleFrom(
                minimumSize: const Size(
                  AppSizes.buttonMinWidth,
                  AppSizes.minTouchTarget,
                ),
              ),
              onPressed: onRetry,
              child: Text(l10n.retry),
            ),
          ],
        ),
      );
    }
    if (state.isLoadingMore) {
      return const Padding(
        key: Key('products-loading-more'),
        padding: EdgeInsets.all(AppSpacing.space4),
        child: LoadingView(),
      );
    }
    return const SizedBox(height: AppSpacing.space4);
  }
}

class _GridSkeleton extends StatelessWidget {
  const _GridSkeleton();

  @override
  Widget build(BuildContext context) => SliverPadding(
    padding: const EdgeInsets.all(AppSpacing.space4),
    sliver: SliverToBoxAdapter(
      child: SkeletonScope(
        key: const Key('products-loading'),
        child: Column(
          spacing: AppSpacing.space3,
          children: [
            for (var row = 0; row < 2; row++)
              const Row(
                spacing: AppSpacing.space3,
                children: [
                  Expanded(
                    child: AspectRatio(aspectRatio: 1, child: SkeletonBox()),
                  ),
                  Expanded(
                    child: AspectRatio(aspectRatio: 1, child: SkeletonBox()),
                  ),
                ],
              ),
          ],
        ),
      ),
    ),
  );
}
