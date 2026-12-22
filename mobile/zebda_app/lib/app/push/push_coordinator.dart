import 'dart:async';

import 'package:flutter/scheduler.dart';
import 'package:riverpod_annotation/riverpod_annotation.dart';

import '../../core/platform/app_platform.dart';
import '../../core/push/push_messaging.dart';
import '../../core/storage/device_id_store.dart';
import '../../features/auth/domain/auth_state.dart';
import '../../features/auth/presentation/auth_controller.dart';
import '../../features/auth/presentation/splash_intro.dart';
import '../../features/notifications/presentation/notifications_controller.dart';
import '../../features/orders/presentation/order_details_controller.dart';
import '../../features/orders/presentation/orders_list_controller.dart';
import '../../features/profile/data/profile_repository_provider.dart';
import '../auth_redirect.dart';
import '../deep_links.dart';
import '../router.dart';

part 'push_coordinator.g.dart';

/// Push behaviour of the app (P4 design note 7, 07 "P4 scope", D9), over
/// the [PushMessaging] port. Started by `ZebdaApp` and kept alive.
@Riverpod(keepAlive: true)
PushCoordinator pushCoordinator(Ref ref) {
  final coordinator = PushCoordinator._(ref);
  ref.onDispose(coordinator._dispose);
  coordinator._start();
  return coordinator;
}

/// - **Token registration:** on every transition into [Authenticated]
///   (sign-in or a restored session) and on each token refresh while
///   signed in, `PUT /me/devices/current` with the sign-in device id
///   (`deviceIdStoreProvider`, D6), the platform and the token. Never for
///   guests or without a token; best effort (failures are dropped).
/// - **Foreground message:** (the adapter shows the local notification)
///   refreshes the inbox; an order link also reloads that order's M18 and
///   M17.
/// - **Tapped message** (running app, or the one that launched it, handled
///   once after the session is known and the splash is done): only an
///   allow-listed link ([DeepLinks.resolve]) is opened; tabs are switched
///   to, other pages pushed for a customer; a signed-out user goes through
///   M02 with `from`.
///
/// Session end (`deleteToken`) stays in `AuthController` (C1).
final class PushCoordinator {
  PushCoordinator._(this._ref);

  final Ref _ref;
  final _subscriptions = <StreamSubscription<Object?>>[];
  bool _disposed = false;

  /// The launching message, until it can be opened.
  PushMessage? _pendingInitial;

  PushMessaging get _push => _ref.read(pushMessagingProvider);
  AuthState get _auth => _ref.read(authControllerProvider);
  bool get _signedIn => _auth is Authenticated;

  void _start() {
    _ref
      ..listen<AuthState>(
        authControllerProvider,
        _onAuthChanged,
        fireImmediately: true,
      )
      ..listen<bool>(splashIntroProvider, (_, _) => _openInitialWhenReady());
    _subscriptions
      ..add(_push.onTokenRefresh.listen(_onTokenRefresh))
      ..add(_push.onForegroundMessage.listen(_onForegroundMessage))
      ..add(_push.onOpenedMessage.listen(_open));
    unawaited(_loadInitialMessage());
  }

  void _dispose() {
    _disposed = true;
    for (final subscription in _subscriptions) {
      unawaited(subscription.cancel());
    }
  }

  void _onAuthChanged(AuthState? previous, AuthState next) {
    if (next is Authenticated &&
        (previous is! Authenticated ||
            previous.customerId != next.customerId)) {
      unawaited(_register());
    }
    _openInitialWhenReady();
  }

  void _onTokenRefresh(String token) {
    // Checked here and again in _register: intended defence in depth.
    if (_signedIn) {
      unawaited(_register(token));
    }
  }

  /// `PUT /me/devices/current`; never throws.
  Future<void> _register([String? refreshedToken]) async {
    try {
      final token = refreshedToken ?? await _push.getToken();
      if (token == null || token.isEmpty || _disposed || !_signedIn) {
        return;
      }
      // The id sent at sign-in (OTP verify, password login, refresh): D6.
      final deviceId = await _ref.read(deviceIdStoreProvider).getOrCreate();
      if (_disposed || !_signedIn) {
        return;
      }
      await _ref
          .read(profileRepositoryProvider)
          .registerCurrentDevice(
            deviceId: deviceId,
            platform: _ref.read(appPlatformProvider),
            fcmToken: token,
          );
    } on Object {
      // Best effort: the next sign-in, start or token refresh tries again.
    }
  }

  void _onForegroundMessage(PushMessage message) {
    if (!_signedIn) {
      return;
    }
    unawaited(_ref.read(notificationsControllerProvider.notifier).refresh());
    final orderId = DeepLinks.orderIdOf(message.deepLink);
    if (orderId != null) {
      _ref
        ..invalidate(orderDetailsControllerProvider(orderId))
        ..invalidate(ordersListControllerProvider);
    }
  }

  Future<void> _loadInitialMessage() async {
    final PushMessage? message;
    try {
      message = await _push.getInitialMessage();
    } on Object {
      return;
    }
    if (message == null || _disposed) {
      return;
    }
    _pendingInitial = message;
    _openInitialWhenReady();
  }

  /// Opens the launching message once the session is known and the splash
  /// animation is done, after a frame (so the splash redirect has run).
  void _openInitialWhenReady() {
    final message = _pendingInitial;
    if (message == null ||
        _disposed ||
        _auth is AuthUnknown ||
        !_ref.read(splashIntroProvider)) {
      return;
    }
    _pendingInitial = null;
    SchedulerBinding.instance
      ..addPostFrameCallback((_) {
        if (!_disposed) {
          _open(message);
        }
      })
      ..ensureVisualUpdate();
  }

  void _open(PushMessage message) {
    final location = DeepLinks.resolve(message.deepLink);
    if (location == null) {
      return;
    }
    final router = _ref.read(routerProvider);
    final auth = _auth;
    if (auth is Unauthenticated && !isGuestOpenPath(location)) {
      // Straight to M02: after a session end in this run the redirect would
      // send customer-only pages to Home instead.
      router.go(AppRoutes.withFrom(AppRoutes.login, location));
    } else if (auth.isCustomer && !DeepLinks.isTab(location)) {
      unawaited(router.push<void>(location));
    } else {
      // Tabs, and sessions the redirect still holds (M03a, M04, splash).
      router.go(location);
    }
  }
}
