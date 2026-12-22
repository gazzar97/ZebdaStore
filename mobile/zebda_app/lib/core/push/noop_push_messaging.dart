import 'package:flutter/foundation.dart';

import 'push_messaging.dart';

/// [PushMessaging] without push: no token, no messages, permission never
/// asked. Used when Firebase is not configured (no `google-services.json`)
/// or fails to start, and as the default in tests.
final class NoopPushMessaging implements PushMessaging {
  @override
  bool get isAvailable => false;

  @override
  Future<void> init() async {
    if (kDebugMode) {
      debugPrint('Push messaging disabled (no Firebase configuration).');
    }
  }

  @override
  Future<String?> getToken() async => null;

  @override
  Stream<String> get onTokenRefresh => const Stream.empty();

  @override
  Stream<PushMessage> get onForegroundMessage => const Stream.empty();

  @override
  Stream<PushMessage> get onOpenedMessage => const Stream.empty();

  @override
  Future<PushMessage?> getInitialMessage() async => null;

  @override
  Future<bool> requestPermission() async => false;

  @override
  Future<void> deleteToken() async {}
}
