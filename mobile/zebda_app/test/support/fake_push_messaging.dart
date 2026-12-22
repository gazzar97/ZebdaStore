import 'dart:async';

import 'package:zebda_app/core/push/push_messaging.dart';

/// [PushMessaging] driven by the test: records calls, controllable token,
/// streams and initial message. [deleteTokenBehaviour] lets a test make
/// `deleteToken` throw or hang.
class FakePushMessaging implements PushMessaging {
  FakePushMessaging({
    this.token,
    this.permissionGranted = true,
    this.isAvailable = true,
  });

  @override
  bool isAvailable;

  String? token;
  bool permissionGranted;
  PushMessage? initialMessage;

  /// Runs inside [deleteToken] (after it is counted); default: completes.
  Future<void> Function()? deleteTokenBehaviour;

  /// Every call in order (`init`, `getToken`, `requestPermission`,
  /// `deleteToken`, `getInitialMessage`), for ordering assertions.
  final List<String> calls = [];

  final tokenRefreshes = StreamController<String>.broadcast(sync: true);
  final foregroundMessages = StreamController<PushMessage>.broadcast(
    sync: true,
  );
  final openedMessages = StreamController<PushMessage>.broadcast(sync: true);

  int get deleteTokenCalls => calls.where((c) => c == 'deleteToken').length;
  int get requestPermissionCalls =>
      calls.where((c) => c == 'requestPermission').length;

  @override
  Future<void> init() async => calls.add('init');

  @override
  Future<String?> getToken() async {
    calls.add('getToken');
    return token;
  }

  @override
  Stream<String> get onTokenRefresh => tokenRefreshes.stream;

  @override
  Stream<PushMessage> get onForegroundMessage => foregroundMessages.stream;

  @override
  Stream<PushMessage> get onOpenedMessage => openedMessages.stream;

  @override
  Future<PushMessage?> getInitialMessage() async {
    calls.add('getInitialMessage');
    return initialMessage;
  }

  @override
  Future<bool> requestPermission() async {
    calls.add('requestPermission');
    return permissionGranted;
  }

  @override
  Future<void> deleteToken() async {
    calls.add('deleteToken');
    await deleteTokenBehaviour?.call();
  }

  Future<void> dispose() async {
    await tokenRefreshes.close();
    await foregroundMessages.close();
    await openedMessages.close();
  }
}
