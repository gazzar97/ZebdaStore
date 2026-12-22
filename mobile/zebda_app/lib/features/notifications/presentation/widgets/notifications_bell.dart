import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';

import '../../../../app/routes.dart';
import '../../../../l10n/gen/app_localizations.dart';
import '../../../auth/domain/auth_state.dart';
import '../../../auth/presentation/auth_controller.dart';
import '../notifications_controller.dart';

/// M05 app-bar bell (07 "P4 scope"): opens M21, with an M3 badge showing
/// the API's `unreadCount` (the last loaded value while refreshing). Hidden
/// at 0 and when the inbox failed; not rendered at all for guests or
/// sessions that are not yet a customer (no inbox request then, D4).
class NotificationsBell extends ConsumerWidget {
  const NotificationsBell({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final isCustomer = ref.watch(
      authControllerProvider.select((auth) => auth.isCustomer),
    );
    if (!isCustomer) {
      return const SizedBox.shrink();
    }
    final inbox = ref.watch(notificationsControllerProvider);
    final count = inbox.hasError ? 0 : inbox.value?.unreadCount ?? 0;
    return IconButton(
      key: const Key('notifications-bell'),
      tooltip: AppLocalizations.of(context).notificationsTitle,
      onPressed: () => context.push(AppRoutes.notifications),
      icon: Badge.count(
        key: const Key('notifications-badge'),
        count: count,
        isLabelVisible: count > 0,
        child: const Icon(Icons.notifications_outlined),
      ),
    );
  }
}
