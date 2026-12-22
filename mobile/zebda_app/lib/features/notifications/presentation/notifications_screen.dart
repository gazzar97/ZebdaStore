import 'dart:async';

import 'package:flutter/scheduler.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../app/deep_links.dart';
import '../../../app/routes.dart';
import '../../../app/theme/app_tokens.dart';
import '../../../core/format/date_format.dart';
import '../../../core/time/clock.dart';
import '../../../core/ui/feedback.dart';
import '../../../l10n/gen/app_localizations.dart';
import '../domain/notifications.dart';
import 'notifications_controller.dart';

/// M21 notifications (07 v1.9): newest first, title, body and relative
/// Cairo time; unread items in `titleMedium` (bolder) with a leading dot; the
/// mark-all action only while something is unread. A tap marks the item
/// read, then opens its link when the allow-list accepts it (else stays).
/// Opening M21 refreshes the inbox but marks nothing read.
class NotificationsScreen extends ConsumerStatefulWidget {
  const NotificationsScreen({super.key});

  @override
  ConsumerState<NotificationsScreen> createState() =>
      _NotificationsScreenState();
}

class _NotificationsScreenState extends ConsumerState<NotificationsScreen> {
  bool _markingAll = false;

  NotificationsController get _notifier =>
      ref.read(notificationsControllerProvider.notifier);

  @override
  void initState() {
    super.initState();
    SchedulerBinding.instance.addPostFrameCallback((_) {
      // Already loaded (e.g. by the bell): load again. A first load is
      // already running otherwise.
      if (mounted && !ref.read(notificationsControllerProvider).isLoading) {
        unawaited(_notifier.refresh());
      }
    });
  }

  Future<void> _open(AppNotification item) async {
    if (!item.isRead) {
      try {
        await _notifier.markRead(item.id);
      } on Object {
        // Best effort: the link still opens; the dot stays until a refresh.
      }
    }
    if (!mounted) {
      return;
    }
    final location = DeepLinks.resolve(item.deepLink);
    if (location == null || location == AppRoutes.notifications) {
      return;
    }
    // Bottom-bar tabs are switched to; other pages open on top of M21.
    if (location == AppRoutes.home || location == AppRoutes.cart) {
      context.go(location);
    } else {
      unawaited(context.push(location));
    }
  }

  Future<void> _markAllRead() async {
    setState(() => _markingAll = true);
    try {
      await _notifier.markAllRead();
    } on Object catch (error) {
      if (mounted) {
        showSnack(context, failureMessage(AppLocalizations.of(context), error));
      }
    } finally {
      if (mounted) {
        setState(() => _markingAll = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final inbox = ref.watch(notificationsControllerProvider);
    final value = inbox.value;
    final now = ref.watch(clockProvider)();

    final Widget body;
    if (inbox.hasError && !inbox.isLoading) {
      body = ErrorRetryView(error: inbox.error, onRetry: _notifier.refresh);
    } else if (value == null) {
      body = const LoadingView(key: Key('notifications-loading'));
    } else {
      body = RefreshIndicator(
        onRefresh: _notifier.refresh,
        child: value.items.isEmpty
            ? const _Empty()
            : ListView.separated(
                key: const Key('notifications-list'),
                physics: const AlwaysScrollableScrollPhysics(),
                itemCount: value.items.length,
                separatorBuilder: (_, _) =>
                    const Divider(height: AppSizes.borderWidth),
                itemBuilder: (context, index) {
                  final item = value.items[index];
                  return _NotificationTile(
                    key: Key('notification-${item.id}'),
                    item: item,
                    time: formatRelativeCairo(item.createdAt, now, l10n),
                    onTap: () => _open(item),
                  );
                },
              ),
      );
    }

    final showMarkAll =
        value != null && value.unreadCount > 0 && !inbox.hasError;
    return Scaffold(
      appBar: AppBar(
        title: Text(l10n.notificationsTitle),
        actions: [
          if (showMarkAll)
            Padding(
              padding: const EdgeInsetsDirectional.only(end: AppSpacing.space2),
              child: TextButton(
                key: const Key('notifications-mark-all'),
                style: TextButton.styleFrom(
                  minimumSize: const Size(
                    AppSizes.minTouchTarget,
                    AppSizes.minTouchTarget,
                  ),
                ),
                onPressed: _markingAll ? null : _markAllRead,
                child: Text(l10n.markAllRead),
              ),
            ),
        ],
      ),
      body: SafeArea(child: body),
    );
  }
}

class _NotificationTile extends StatelessWidget {
  const _NotificationTile({
    required this.item,
    required this.time,
    required this.onTap,
    super.key,
  });

  final AppNotification item;
  final String time;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    final colors = theme.colorScheme;
    final unread = !item.isRead;
    return MergeSemantics(
      child: InkWell(
        onTap: onTap,
        child: ConstrainedBox(
          constraints: const BoxConstraints(minHeight: AppSizes.listItemHeight),
          child: Padding(
            padding: const EdgeInsetsDirectional.symmetric(
              horizontal: AppSpacing.space4,
              vertical: AppSpacing.space3,
            ),
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              spacing: AppSpacing.space3,
              children: [
                SizedBox(
                  width: AppSpacing.space2,
                  height: AppSizes.icon,
                  child: unread
                      ? Center(
                          child: Semantics(
                            label: l10n.notificationUnread,
                            child: Container(
                              key: const Key('notification-unread-dot'),
                              width: AppSpacing.space2,
                              height: AppSpacing.space2,
                              decoration: BoxDecoration(
                                color: colors.primary,
                                shape: BoxShape.circle,
                              ),
                            ),
                          ),
                        )
                      : null,
                ),
                Icon(
                  switch (item.type) {
                    NotificationType.orderStatus =>
                      Icons.local_shipping_outlined,
                    NotificationType.unknown => Icons.notifications_outlined,
                  },
                  key: const Key('notification-icon'),
                  size: AppSizes.icon,
                  color: unread ? colors.primary : colors.onSurfaceVariant,
                ),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    spacing: AppSpacing.space1,
                    children: [
                      Text(
                        item.title,
                        key: const Key('notification-title'),
                        style: unread
                            ? theme.textTheme.titleMedium
                            : theme.textTheme.bodyLarge,
                      ),
                      Text(
                        item.body,
                        style: theme.textTheme.bodyMedium?.copyWith(
                          color: colors.onSurfaceVariant,
                        ),
                      ),
                      Text(
                        time,
                        key: const Key('notification-time'),
                        style: theme.textTheme.bodySmall?.copyWith(
                          color: colors.onSurfaceVariant,
                        ),
                      ),
                    ],
                  ),
                ),
              ],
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
    final theme = Theme.of(context);
    return LayoutBuilder(
      // Scrollable so pull-to-refresh also works on the empty state.
      builder: (context, constraints) => SingleChildScrollView(
        physics: const AlwaysScrollableScrollPhysics(),
        child: ConstrainedBox(
          constraints: BoxConstraints(minHeight: constraints.maxHeight),
          child: Center(
            child: Padding(
              padding: const EdgeInsets.all(AppSpacing.space6),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                spacing: AppSpacing.space4,
                children: [
                  Icon(
                    Icons.notifications_none_outlined,
                    size: AppSizes.categoryAvatar,
                    color: theme.colorScheme.onSurfaceVariant,
                  ),
                  Text(
                    AppLocalizations.of(context).notificationsEmpty,
                    key: const Key('notifications-empty'),
                    style: theme.textTheme.titleMedium,
                    textAlign: TextAlign.center,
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
