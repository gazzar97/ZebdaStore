import 'package:riverpod_annotation/riverpod_annotation.dart';

import 'noop_push_messaging.dart';

part 'push_messaging.g.dart';

/// Push notifications port (P4 design note 7). The app talks only to this
/// interface: the Firebase adapter when Firebase is configured, else
/// [NoopPushMessaging], which keeps the app working without it (D10).
///
/// Implementations never log tokens or message contents.
abstract interface class PushMessaging {
  /// `false` when push cannot work at all on this build or device (no
  /// Firebase configuration): no token, no messages, no permission dialog.
  bool get isAvailable;

  /// Prepares the messaging SDK (and the Android channel). Called once at
  /// startup by the composition root; throws when push cannot be set up.
  Future<void> init();

  /// The current registration token, or `null` when push is unavailable.
  Future<String?> getToken();

  /// New registration tokens issued while the app runs.
  Stream<String> get onTokenRefresh;

  /// Messages received while the app is in the foreground.
  Stream<PushMessage> get onForegroundMessage;

  /// Messages whose notification was tapped while the app was running.
  Stream<PushMessage> get onOpenedMessage;

  /// The message whose notification launched the app, if any.
  Future<PushMessage?> getInitialMessage();

  /// Asks the user for notification permission; `true` when granted.
  Future<bool> requestPermission();

  /// Deletes the registration token (on every session end, 07 "P4 scope").
  Future<void> deleteToken();
}

/// One push message, from the FCM `data` (`notificationId`, `type`,
/// `deepLink`, 06 §2.2) and `notification` (`title`, `body`) parts. Every
/// field is optional: the app never trusts a payload to be complete.
final class PushMessage {
  const PushMessage({
    this.notificationId,
    this.type,
    this.deepLink,
    this.title,
    this.body,
  });

  /// From an FCM `data` map: only string values are taken; anything else
  /// (missing, number, map) becomes `null`.
  factory PushMessage.fromData(
    Map<String, Object?> data, {
    String? title,
    String? body,
  }) {
    String? text(String key) => switch (data[key]) {
      final String value => value,
      _ => null,
    };
    return PushMessage(
      notificationId: text('notificationId'),
      type: text('type'),
      deepLink: text('deepLink'),
      title: title,
      body: body,
    );
  }

  final String? notificationId;
  final String? type;

  /// Internal app location; resolved through the deep-link allow-list
  /// before any navigation.
  final String? deepLink;
  final String? title;
  final String? body;
}

/// The app's [PushMessaging]. [NoopPushMessaging] unless the composition
/// root (`bootstrap.dart`) overrides it with the adapter it selected.
@Riverpod(keepAlive: true)
PushMessaging pushMessaging(Ref ref) => NoopPushMessaging();
