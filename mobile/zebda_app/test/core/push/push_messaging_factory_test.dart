import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:shared_preferences/shared_preferences.dart';
import 'package:zebda_app/core/push/noop_push_messaging.dart';
import 'package:zebda_app/core/push/push_messaging.dart';
import 'package:zebda_app/core/push/push_messaging_factory.dart';
import 'package:zebda_app/core/push/push_permission.dart';

import '../../support/fake_push_messaging.dart';

/// [PushMessaging] whose `init` fails like Firebase without
/// `google-services.json`, or never completes.
class _FailingPush extends FakePushMessaging {
  _FailingPush({this.hang = false});

  final bool hang;

  @override
  Future<void> init() {
    calls.add('init');
    return hang
        ? Completer<void>().future
        : Future.error(StateError('no google-services.json'));
  }
}

/// P4 C5 (AC 10, D10): Firebase when it starts, else the no-op port; the
/// permission prompt never marks the device without push.
void main() {
  late List<String?> logs;

  setUp(() {
    logs = [];
    final original = debugPrint;
    debugPrint = (message, {wrapWidth}) => logs.add(message);
    addTearDown(() => debugPrint = original);
  });

  group('selectPushMessaging', () {
    test('Firebase starts: its adapter, initialised once', () async {
      final firebase = FakePushMessaging();

      final push = await selectPushMessaging(
        firebase: () => firebase,
        supported: true,
      );

      expect(push, same(firebase));
      expect(firebase.calls, ['init']);
      expect(logs, isEmpty);
    });

    test('init throws (no config): the no-op port, one log line without '
        'details', () async {
      final firebase = _FailingPush();

      final push = await selectPushMessaging(
        firebase: () => firebase,
        supported: true,
      );

      expect(push, isA<NoopPushMessaging>());
      expect(push.isAvailable, isFalse);
      expect(firebase.calls, ['init']);
      expect(logs, hasLength(1));
      expect(logs.single, contains('StateError'));
      expect(logs.single, isNot(contains('google-services')));
    });

    test('constructing the adapter throws: the no-op port', () async {
      final push = await selectPushMessaging(
        firebase: () => throw UnsupportedError('no plugin'),
        supported: true,
      );

      expect(push, isA<NoopPushMessaging>());
    });

    test('init hangs: the no-op port after the timeout', () async {
      final push = await selectPushMessaging(
        firebase: () => _FailingPush(hang: true),
        supported: true,
        timeout: const Duration(milliseconds: 10),
      );

      expect(push, isA<NoopPushMessaging>());
    });

    test('unsupported platform: Firebase is never built', () async {
      var built = false;

      final push = await selectPushMessaging(
        firebase: () {
          built = true;
          return FakePushMessaging();
        },
        supported: false,
      );

      expect(push, isA<NoopPushMessaging>());
      expect(built, isFalse);
      expect(logs, hasLength(1));
    });
  });

  group('PushMessage.fromData (untrusted FCM data)', () {
    test('takes the string fields and the notification part', () {
      final message = PushMessage.fromData(
        {
          'notificationId': 'n-1',
          'type': 'OrderStatus',
          'deepLink': '/orders/1',
          'extra': 'ignored',
        },
        title: 't',
        body: 'b',
      );

      expect(message.notificationId, 'n-1');
      expect(message.type, 'OrderStatus');
      expect(message.deepLink, '/orders/1');
      expect(message.title, 't');
      expect(message.body, 'b');
    });

    test('missing or non-string values become null', () {
      final message = PushMessage.fromData({
        'notificationId': 7,
        'deepLink': {'path': '/orders'},
      });

      expect(message.notificationId, isNull);
      expect(message.type, isNull);
      expect(message.deepLink, isNull);
      expect(message.title, isNull);
    });
  });

  group('PushPermissionPrompt (C3 review suggestion 1)', () {
    setUp(() => SharedPreferences.setMockInitialValues({}));

    test('no-op port: no request and the device is not marked', () async {
      await PushPermissionPrompt(NoopPushMessaging()).requestOnce();

      final prefs = await SharedPreferences.getInstance();
      expect(prefs.getBool(PushPermissionPrompt.askedKey), isNull);
    });

    test('then a push-capable port asks once', () async {
      await PushPermissionPrompt(NoopPushMessaging()).requestOnce();
      final push = FakePushMessaging();
      final prompt = PushPermissionPrompt(push);

      await prompt.requestOnce();
      await prompt.requestOnce();

      expect(push.requestPermissionCalls, 1);
      final prefs = await SharedPreferences.getInstance();
      expect(prefs.getBool(PushPermissionPrompt.askedKey), isTrue);
    });
  });
}
