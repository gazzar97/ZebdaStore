import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/back_to_home.dart';
import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/format/date_format.dart';
import '../../../core/format/money_format.dart';
import '../../../core/ui/feedback.dart';
import '../../../core/ui/zebda_network_image.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/orders.dart';
import 'orders_list_controller.dart';
import 'widgets/order_status_chip.dart';
import 'widgets/order_status_label.dart';

/// M17 `myOrders`: the customer's orders, newest first, 20 per page with
/// infinite scroll and pull-to-refresh; tap → M18. Loading, error with
/// retry and empty (`ordersEmpty` + `browseProducts`) states.
class OrdersScreen extends ConsumerWidget {
  const OrdersScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final l10n = AppLocalizations.of(context);
    final orders = ref.watch(ordersListControllerProvider);
    final value = orders.value;
    final controller = ref.read(ordersListControllerProvider.notifier);

    final List<Widget> content;
    if (orders.hasError && !orders.isLoading) {
      content = [
        SliverFillRemaining(
          hasScrollBody: false,
          child: ErrorRetryView(
            error: orders.error,
            onRetry: () => ref.invalidate(ordersListControllerProvider),
          ),
        ),
      ];
    } else if (value == null || (orders.isLoading && !orders.isRefreshing)) {
      content = const [
        SliverFillRemaining(
          hasScrollBody: false,
          child: LoadingView(key: Key('orders-loading')),
        ),
      ];
    } else if (value.items.isEmpty) {
      content = const [
        SliverFillRemaining(hasScrollBody: false, child: _Empty()),
      ];
    } else {
      content = [
        SliverPadding(
          padding: const EdgeInsets.all(AppSpacing.space4),
          sliver: SliverList.separated(
            itemCount: value.items.length,
            separatorBuilder: (_, _) =>
                const SizedBox(height: AppSpacing.space3),
            itemBuilder: (context, index) {
              final order = value.items[index];
              return OrderCard(
                order: order,
                onTap: () => context.push(AppRoutes.orderPath(order.id)),
              );
            },
          ),
        ),
        SliverToBoxAdapter(
          child: _Footer(
            state: value,
            onRetry: () => controller.retryLoadMore(),
          ),
        ),
      ];
    }

    // Opened with `go` (e.g. "already placed" from M14) M17 is alone: back
    // goes Home instead of leaving the app (C3 review suggestion 4).
    return BackToHomeScope(
      child: Scaffold(
        appBar: AppBar(
          leading: context.canPop() ? null : const BackToHomeButton(),
          title: Text(l10n.myOrders),
        ),
        body: SafeArea(
          child: NotificationListener<ScrollNotification>(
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
                  // The error state (with retry) replaces the list.
                }
              },
              child: CustomScrollView(
                key: const Key('orders-scroll'),
                physics: const AlwaysScrollableScrollPhysics(),
                slivers: content,
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// One M17 card: thumbnail, order number (LTR island), placed date (Cairo),
/// status chip, product count and total.
class OrderCard extends StatelessWidget {
  const OrderCard({required this.order, required this.onTap, super.key});

  final OrderSummary order;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final colors = theme.colorScheme;
    final date = formatCairoDate(order.placedAt);
    final items = l10n.orderItemCount(order.itemCount);
    final total = formatMoney(order.total, l10n);
    return Card(
      key: Key('order-card-${order.id}'),
      margin: EdgeInsets.zero,
      clipBehavior: Clip.antiAlias,
      child: Semantics(
        button: true,
        label: l10n.orderCardSemantics(
          order.orderNumber,
          date,
          order.status.label(l10n),
          items,
          total,
        ),
        excludeSemantics: true,
        child: InkWell(
          onTap: onTap,
          child: ConstrainedBox(
            constraints: const BoxConstraints(
              minHeight: AppSizes.minTouchTarget,
            ),
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.space3),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                spacing: AppSpacing.space3,
                children: [
                  ClipRRect(
                    borderRadius: BorderRadius.circular(AppRadius.sm),
                    child: SizedBox.square(
                      dimension: AppSizes.thumbnail,
                      child: ZebdaNetworkImage(url: order.imageUrl),
                    ),
                  ),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      spacing: AppSpacing.space1,
                      children: [
                        Text(
                          order.orderNumber,
                          key: const Key('order-number'),
                          textDirection: TextDirection.ltr,
                          style: theme.textTheme.titleSmall,
                        ),
                        Text(
                          date,
                          key: const Key('order-date'),
                          style: theme.textTheme.bodySmall?.copyWith(
                            color: colors.onSurfaceVariant,
                          ),
                        ),
                        OrderStatusChip(status: order.status),
                        Wrap(
                          spacing: AppSpacing.space2,
                          alignment: WrapAlignment.spaceBetween,
                          children: [
                            Text(
                              items,
                              key: const Key('order-items'),
                              style: theme.textTheme.bodyMedium,
                            ),
                            Text(
                              total,
                              key: const Key('order-total'),
                              style: theme.textTheme.titleSmall,
                            ),
                          ],
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _Empty extends StatelessWidget {
  const _Empty();

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(AppSpacing.space6),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          spacing: AppSpacing.space4,
          children: [
            Icon(
              Icons.receipt_long_outlined,
              size: AppSizes.categoryAvatar,
              color: Theme.of(context).colorScheme.onSurfaceVariant,
            ),
            Text(
              l10n.ordersEmpty,
              key: const Key('orders-empty'),
              style: Theme.of(context).textTheme.titleMedium,
              textAlign: TextAlign.center,
            ),
            FilledButton(
              key: const Key('orders-browse'),
              style: FilledButton.styleFrom(
                minimumSize: const Size(
                  AppSizes.buttonMinWidth,
                  AppSizes.minTouchTarget,
                ),
              ),
              onPressed: () => context.go(AppRoutes.home),
              child: Text(l10n.browseProducts),
            ),
          ],
        ),
      ),
    );
  }
}

class _Footer extends StatelessWidget {
  const _Footer({required this.state, required this.onRetry});

  final PagedOrders state;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    if (state.loadMoreError != null) {
      return Padding(
        key: const Key('orders-load-more-error'),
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
              key: const Key('orders-load-more-retry'),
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
        key: Key('orders-loading-more'),
        padding: EdgeInsets.all(AppSpacing.space4),
        child: LoadingView(),
      );
    }
    return const SizedBox(height: AppSpacing.space4);
  }
}
