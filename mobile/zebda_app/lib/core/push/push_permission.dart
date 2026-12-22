import 'package:riverpod_annotation/riverpod_annotation.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'push_messaging.dart';

part 'push_permission.g.dart';

/// Asks for notification permission once per device: the first time M16
/// is shown (D-053, 07 "P4 scope"), never at app start. The flag lives in
/// `shared_preferences` (not sensitive) under [askedKey].
final class PushPermissionPrompt {
  PushPermissionPrompt(
    this._push, {
    Future<SharedPreferences> Function()? preferences,
  }) : _preferences = preferences ?? SharedPreferences.getInstance;

  static const askedKey = 'zebda.push.permissionAsked';

  final PushMessaging _push;
  final Future<SharedPreferences> Function() _preferences;
  Future<void>? _running;

  /// Calls [PushMessaging.requestPermission] unless it was asked before on
  /// this device or push is unavailable ([PushMessaging.isAvailable]).
  /// Best effort: never throws. Concurrent calls share one run.
  Future<void> requestOnce() => _running ??= _request().whenComplete(() {
    _running = null;
  });

  Future<void> _request() async {
    if (!_push.isAvailable) {
      // No push on this build: no dialog, so the device is not marked as
      // asked (a later build with Firebase still asks once).
      return;
    }
    try {
      final prefs = await _preferences();
      if (prefs.getBool(askedKey) ?? false) {
        return;
      }
      // Marked first: a dismissed or failed prompt is not repeated.
      await prefs.setBool(askedKey, true);
      await _push.requestPermission();
    } on Object {
      // Push is optional; M16 works the same without it.
    }
  }
}

@Riverpod(keepAlive: true)
PushPermissionPrompt pushPermissionPrompt(Ref ref) =>
    PushPermissionPrompt(ref.watch(pushMessagingProvider));
