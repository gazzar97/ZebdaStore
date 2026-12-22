import 'dart:async';

import 'package:flutter/widgets.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../features/auth/domain/auth_state.dart';
import '../features/auth/presentation/auth_controller.dart';
import '../features/notifications/presentation/notifications_controller.dart';

part 'app_resume_refresh.g.dart';

/// Refreshes the notifications inbox when the app comes back to the
/// foreground with a customer signed in (07 "P4 scope", M21 and the bell).
/// Watched by the app root, so it lives with the app.
@Riverpod(keepAlive: true)
AppLifecycleListener appResumeRefresh(Ref ref) {
  final listener = AppLifecycleListener(
    onResume: () {
      if (ref.read(authControllerProvider).isCustomer) {
        unawaited(ref.read(notificationsControllerProvider.notifier).refresh());
      }
    },
  );
  ref.onDispose(listener.dispose);
  return listener;
}
