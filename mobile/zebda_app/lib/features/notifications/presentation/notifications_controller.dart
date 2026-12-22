import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../../core/api/api_client_provider.dart';
import '../../../core/state/no_retry.dart';
import '../../auth/domain/auth_state.dart';
import '../../auth/presentation/auth_controller.dart';
import '../data/api_notifications_repository.dart';
import '../domain/notifications.dart';

part 'notifications_controller.g.dart';

@Riverpod(keepAlive: true)
NotificationsRepository notificationsRepository(Ref ref) =>
    ApiNotificationsRepository(ref.watch(apiClientProvider));

/// The inbox owner: a customer (complete profile, no password step), else
/// `null`. `GET /me/notifications` needs a complete profile (D4).
String? _inboxOwner(AuthState auth) =>
    auth is Authenticated && auth.isCustomer ? auth.customerId : null;

/// The in-app inbox (M21) and the unread count (M05 bell). Kept alive.
/// Without a customer session it holds [NotificationsInbox.empty] and makes
/// no request; it resets when the session ends.
///
/// Refreshed when M21 opens, on app resume (`lib/app/`) and on push receipt
/// (C5) through [refresh]. No automatic retry: a failure (e.g. an unknown
/// `type`, D-040) is the error state until the next refresh.
@Riverpod(keepAlive: true, retry: noRetry)
class NotificationsController extends _$NotificationsController {
  bool _hasOwner = false;

  @override
  Future<NotificationsInbox> build() {
    final owner = ref.watch(authControllerProvider.select(_inboxOwner));
    final repository = ref.watch(notificationsRepositoryProvider);
    _hasOwner = owner != null;
    if (owner == null) {
      return Future.value(NotificationsInbox.empty);
    }
    return repository.list();
  }

  /// Loads the inbox again. Never throws: a failure becomes the error state.
  /// Does nothing without a customer session.
  ///
  /// Single-flight with one trailing run: push receipt, app resume and
  /// opening M21 often coincide (a tapped push resumes the app). Calls
  /// during a load share it and cause exactly one more load after it, so
  /// the last call still sees data newer than its own trigger.
  Future<void> refresh() {
    if (!_hasOwner) {
      return Future.value();
    }
    final running = _refreshing;
    if (running != null) {
      _refreshAgain = true;
      return running;
    }
    return _refreshing = _refreshLoop().whenComplete(() => _refreshing = null);
  }

  Future<void>? _refreshing;
  bool _refreshAgain = false;

  Future<void> _refreshLoop() async {
    do {
      _refreshAgain = false;
      ref.invalidateSelf();
      try {
        await future;
      } on Object {
        // The error state (with retry) shows it.
      }
    } while (_refreshAgain && ref.mounted && _hasOwner);
  }

  /// Marks [id] read (`{ids: [id]}`) and completes once the API accepted
  /// it; the inbox refresh then runs in the background (M21 navigates at
  /// once, C4 review suggestion 2). Throws the marking's `ApiFailure`.
  Future<void> markRead(String id) async {
    await ref.read(notificationsRepositoryProvider).markRead([id]);
    if (ref.mounted) {
      unawaited(refresh());
    }
  }

  /// Marks every row read (`{all: true}`), then refreshes. Throws the
  /// marking's `ApiFailure`.
  Future<void> markAllRead() async {
    await ref.read(notificationsRepositoryProvider).markAllRead();
    await _refreshIfMounted();
  }

  Future<void> _refreshIfMounted() async {
    if (ref.mounted) {
      await refresh();
    }
  }
}
