import 'dart:async';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';

import 'push_messaging.dart';

/// [PushMessaging] over Firebase Cloud Messaging (Android, D10). A thin
/// wrapper with no app logic: SDK calls and payload mapping
/// ([PushMessage.fromData]) only. Excluded from unit-test coverage because
/// it needs the Firebase platform channels; the app logic lives in
/// `PushCoordinator`, tested with a fake port.
///
/// Foreground messages are shown as a local notification on the
/// [channelId] channel (FCM shows nothing itself while the app is in the
/// foreground); tapping it is reported on [onOpenedMessage] like a tapped
/// FCM notification. Never logs tokens or message contents.
final class FirebasePushMessaging implements PushMessaging {
  FirebasePushMessaging({
    required this.channelName,
    FlutterLocalNotificationsPlugin? localNotifications,
  }) : _local = localNotifications ?? FlutterLocalNotificationsPlugin();

  /// Android channel for order updates; also the manifest's
  /// `default_notification_channel_id` (background FCM notifications).
  static const channelId = 'orders';

  /// The launcher icon until a monochrome status-bar icon exists (P7.8).
  static const _icon = '@mipmap/ic_launcher';

  /// User-visible channel name, from the ARB (passed by the composition
  /// root; `core` holds no UI text).
  final String channelName;

  final FlutterLocalNotificationsPlugin _local;
  final _foreground = StreamController<PushMessage>.broadcast();
  final _opened = StreamController<PushMessage>.broadcast();
  int _nextLocalId = 0;

  FirebaseMessaging get _messaging => FirebaseMessaging.instance;

  @override
  bool get isAvailable => true;

  /// Throws when Firebase is not configured (no `google-services.json`):
  /// the composition root then falls back to the no-op port.
  @override
  Future<void> init() async {
    await Firebase.initializeApp();
    await _local.initialize(
      settings: const InitializationSettings(
        android: AndroidInitializationSettings(_icon),
      ),
      onDidReceiveNotificationResponse: (response) =>
          _opened.add(PushMessage(deepLink: response.payload)),
    );
    await _local
        .resolvePlatformSpecificImplementation<
          AndroidFlutterLocalNotificationsPlugin
        >()
        ?.createNotificationChannel(
          AndroidNotificationChannel(
            channelId,
            channelName,
            importance: Importance.high,
          ),
        );
    FirebaseMessaging.onMessage.listen((remote) {
      final message = _map(remote);
      unawaited(_show(message));
      _foreground.add(message);
    });
    FirebaseMessaging.onMessageOpenedApp.listen(
      (remote) => _opened.add(_map(remote)),
    );
  }

  Future<void> _show(PushMessage message) async {
    try {
      await _local.show(
        id: _nextLocalId++,
        title: message.title,
        body: message.body,
        notificationDetails: NotificationDetails(
          android: AndroidNotificationDetails(
            channelId,
            channelName,
            importance: Importance.high,
            priority: Priority.high,
          ),
        ),
        payload: message.deepLink,
      );
    } on Object {
      // The in-app inbox still refreshes; a missing banner is not fatal.
    }
  }

  static PushMessage _map(RemoteMessage remote) => PushMessage.fromData(
    remote.data,
    title: remote.notification?.title,
    body: remote.notification?.body,
  );

  // Registration tokens on purpose: the API sends to FCM registration
  // tokens (06 §2.2, B5), and the newer FID `register()` API fails on
  // Android unless FID registration is enabled for the project.
  @override
  // ignore: deprecated_member_use
  Future<String?> getToken() => _messaging.getToken();

  @override
  // ignore: deprecated_member_use
  Stream<String> get onTokenRefresh => _messaging.onTokenRefresh;

  @override
  Stream<PushMessage> get onForegroundMessage => _foreground.stream;

  @override
  Stream<PushMessage> get onOpenedMessage => _opened.stream;

  /// The FCM notification that launched the app, else a tapped local
  /// notification (shown in the foreground) that launched it.
  @override
  Future<PushMessage?> getInitialMessage() async {
    final remote = await _messaging.getInitialMessage();
    if (remote != null) {
      return _map(remote);
    }
    final launch = await _local.getNotificationAppLaunchDetails();
    final response = launch?.notificationResponse;
    if (launch == null ||
        !launch.didNotificationLaunchApp ||
        response == null) {
      return null;
    }
    return PushMessage(deepLink: response.payload);
  }

  @override
  Future<bool> requestPermission() async {
    final settings = await _messaging.requestPermission();
    return switch (settings.authorizationStatus) {
      AuthorizationStatus.authorized || AuthorizationStatus.provisional => true,
      _ => false,
    };
  }

  @override
  // ignore: deprecated_member_use
  Future<void> deleteToken() => _messaging.deleteToken();
}
