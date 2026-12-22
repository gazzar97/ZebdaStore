import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:zebda_app/core/push/noop_push_messaging.dart';
import 'package:zebda_app/core/push/push_messaging.dart';

/// P4 C1 design item 3: the app works without Firebase.
void main() {
  late NoopPushMessaging push;

  setUp(() => push = NoopPushMessaging());

  test('init logs one line in debug and nothing else', () async {
    final lines = <String?>[];
    final original = debugPrint;
    debugPrint = (message, {wrapWidth}) => lines.add(message);
    addTearDown(() => debugPrint = original);

    await push.init();

    expect(lines, hasLength(1));
  });

  test('no token, no permission, delete is a no-op; unavailable', () async {
    expect(push.isAvailable, isFalse);
    expect(await push.getToken(), isNull);
    expect(await push.requestPermission(), isFalse);
    await expectLater(push.deleteToken(), completes);
    expect(await push.getInitialMessage(), isNull);
  });

  test('every stream is empty and completes', () async {
    expect(await push.onTokenRefresh.isEmpty, isTrue);
    expect(await push.onForegroundMessage.isEmpty, isTrue);
    expect(await push.onOpenedMessage.isEmpty, isTrue);
  });

  test('pushMessagingProvider defaults to the no-op adapter (kept alive)', () {
    final container = ProviderContainer();
    addTearDown(container.dispose);

    final first = container.read(pushMessagingProvider);

    expect(first, isA<NoopPushMessaging>());
    expect(container.read(pushMessagingProvider), same(first));
  });

  test('PushMessage fields are all optional', () {
    const empty = PushMessage();
    const full = PushMessage(
      notificationId: 'n-1',
      type: 'OrderStatus',
      deepLink: '/orders/1',
      title: 't',
      body: 'b',
    );

    expect(empty.deepLink, isNull);
    expect(full.deepLink, '/orders/1');
    expect(full.notificationId, 'n-1');
    expect(full.type, 'OrderStatus');
    expect(full.title, 't');
    expect(full.body, 'b');
  });
}
