import 'package:flutter/foundation.dart';

import 'noop_push_messaging.dart';
import 'push_messaging.dart';

/// Upper bound for the push SDK start-up; the app never waits longer.
const pushInitTimeout = Duration(seconds: 5);

/// Picks the app's [PushMessaging] (D10): [firebase] when [supported] and
/// its `init()` succeeds within [timeout]; otherwise (no
/// `google-services.json`, unsupported platform, SDK failure) the
/// [NoopPushMessaging], and the app works the same without push. Never
/// throws.
Future<PushMessaging> selectPushMessaging({
  required PushMessaging Function() firebase,
  required bool supported,
  Duration timeout = pushInitTimeout,
}) async {
  if (supported) {
    try {
      final push = firebase();
      await push.init().timeout(timeout);
      return push;
    } on Object catch (error) {
      if (kDebugMode) {
        // The error type only: never tokens or payloads.
        debugPrint(
          'Push messaging disabled (${error.runtimeType} at start-up).',
        );
      }
      return NoopPushMessaging();
    }
  }
  // Logs once that push is disabled.
  final noop = NoopPushMessaging();
  await noop.init();
  return noop;
}
