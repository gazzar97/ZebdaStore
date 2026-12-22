import 'dart:async';

import 'package:flutter/scheduler.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../app/theme/zebda_colors.dart';
import '../../../core/format/money_format.dart';
import '../../../core/push/push_permission.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/checkout.dart';

/// M16 order placed (07 v1.9): success icon and headline, the order number
/// (LTR island), the amount to pay in cash on delivery, what happens next,
/// and the way to the order (M18) or Home. System back goes Home.
///
/// It is reached with the `201` answer as [placed]. Without it (e.g. a
/// restored route) it replaces itself with M18 for [orderId], without an
/// API call. The first M16 on a device asks for notification permission.
class OrderPlacedScreen extends ConsumerStatefulWidget {
  const OrderPlacedScreen({required this.orderId, this.placed, super.key});

  final String orderId;
  final PlacedOrder? placed;

  @override
  ConsumerState<OrderPlacedScreen> createState() => _OrderPlacedScreenState();
}

class _OrderPlacedScreenState extends ConsumerState<OrderPlacedScreen> {
  @override
  void initState() {
    super.initState();
    SchedulerBinding.instance.addPostFrameCallback((_) {
      if (!mounted) {
        return;
      }
      if (widget.placed == null) {
        context.go(AppRoutes.orderPath(widget.orderId));
      } else {
        unawaited(ref.read(pushPermissionPromptProvider).requestOnce());
      }
    });
  }

  @override
  Widget build(BuildContext context) {
    final placed = widget.placed;
    if (placed == null) {
      return const Scaffold(body: LoadingView());
    }
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final number =
        '$leftToRightIsolate${placed.orderNumber}$popDirectionalIsolate';
    return PopScope(
      canPop: false,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) {
          context.go(AppRoutes.home);
        }
      },
      child: Scaffold(
        body: SafeArea(
          child: Center(
            child: SingleChildScrollView(
              key: const Key('order-placed'),
              padding: const EdgeInsets.all(AppSpacing.space6),
              child: Column(
                spacing: AppSpacing.space4,
                children: [
                  Icon(
                    Icons.check_circle,
                    size: AppSizes.categoryAvatar,
                    color: ZebdaColors.of(context).success,
                  ),
                  Semantics(
                    header: true,
                    child: Text(
                      l10n.orderPlacedTitle,
                      style: theme.textTheme.headlineSmall,
                      textAlign: TextAlign.center,
                    ),
                  ),
                  Text(
                    l10n.orderNumberLabel(number),
                    key: const Key('placed-number'),
                    style: theme.textTheme.titleMedium,
                    textAlign: TextAlign.center,
                  ),
                  Text(
                    l10n.orderPlacedPayOnDelivery(
                      formatMoney(placed.total, l10n),
                    ),
                    key: const Key('placed-total'),
                    style: theme.textTheme.titleMedium,
                    textAlign: TextAlign.center,
                  ),
                  Text(
                    l10n.orderPlacedReview,
                    style: theme.textTheme.bodyMedium?.copyWith(
                      color: theme.colorScheme.onSurfaceVariant,
                    ),
                    textAlign: TextAlign.center,
                  ),
                  const SizedBox(height: AppSpacing.space2),
                  FilledButton(
                    key: const Key('placed-track'),
                    style: FilledButton.styleFrom(
                      minimumSize: const Size.fromHeight(
                        AppSizes.minTouchTarget,
                      ),
                    ),
                    onPressed: () =>
                        context.go(AppRoutes.orderPath(placed.orderId)),
                    child: Text(l10n.trackOrder),
                  ),
                  OutlinedButton(
                    key: const Key('placed-home'),
                    style: OutlinedButton.styleFrom(
                      minimumSize: const Size.fromHeight(
                        AppSizes.minTouchTarget,
                      ),
                    ),
                    onPressed: () => context.go(AppRoutes.home),
                    child: Text(l10n.orderPlacedBackHome),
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
